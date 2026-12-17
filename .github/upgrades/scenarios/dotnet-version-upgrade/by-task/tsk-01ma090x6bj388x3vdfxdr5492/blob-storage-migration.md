# Document and picture blob migration

This run moves the legacy UNC-backed **documents** share and the `Pics/` catalog assets into
private Azure Blob containers that the ASP.NET Core host consumes via the shared
`IDocumentStorage`/`IPictureStorage` adapters. The workflow preserves basename overwrite
semantics, never deletes source files, and keeps picture routing compatible with
`/items/{catalogItemId:int}/pic`.

## 1. Inventory and duplicate detection

1. Freeze the legacy host long enough to capture an inventory snapshot. Record both UNC roots
   (documents share and `Pics/`) and their sizes.
2. Produce a manifest sorted by basename to expose duplicates. Example (run from PowerShell on
   Windows; adjust the roots for Linux):

   ```powershell
   $docs = Get-ChildItem '\\fileserver\eshop\documents' -File -Recurse |
       Select-Object @{n='Name';e={$_.Name}}, @{n='FullName';e={$_.FullName}},
                     @{n='Length';e={$_.Length}}, @{n='LastWriteTimeUtc';e={$_.LastWriteTimeUtc}}
   $docs | Sort-Object Name, LastWriteTimeUtc |
       Group-Object Name | Where-Object { $_.Count -gt 1 } |
       ForEach-Object {
           $_.Group | Format-Table -AutoSize
       }
   ```

   Resolve duplicate basenames **before** copying by choosing the winner (latest write wins by
   default) and filing an operator note for every intentional overwrite.
3. Repeat for the `Pics/` folder. The seed assets `1.png` – `12.png` and `dummy.png` must remain
   in the container even if the catalog initializer reloads them later.

## 2. Provision containers and secrets

Create two private containers in the target storage account (example names:
`eshop-documents` and `eshop-pictures`). Grant the migration operator short-lived SAS tokens or
scoped access keys with **write** permissions only. Store the permanent connection strings in
Key Vault or user-secrets and map them to:

```jsonc
"Storage": {
  "Documents": {
    "ConnectionString": "<secret>",
    "ContainerName": "eshop-documents"
  },
  "Pictures": {
    "ConnectionString": "<secret>",
    "ContainerName": "eshop-pictures"
  }
}
```

Never check secrets into source control; update `usersecrets.json`, environment variables, or
Key Vault references instead.

## 3. Copy documents

Use `AzCopy` (v10+) so every transfer goes over HTTPS and can resume. The adapters flatten paths
to basenames, so iterate the share and upload each leaf file with its name:

```powershell
$docDest = "https://$($env:ESHOP_STORAGE_ACCOUNT).blob.core.windows.net/eshop-documents?$env:ESHOP_DOCS_SAS"
Get-ChildItem '\\fileserver\eshop\documents' -File -Recurse | ForEach-Object {
    $name = $_.Name
    azcopy copy $_.FullName "$docDest/$name" --overwrite=ifSourceNewer --check-length=true
}
```

The `--overwrite=ifSourceNewer` flag preserves existing blobs when their length and last-write
match, satisfying the “non-destructive” constraint. Log every blob AzCopy overwrites so operators
can match it to the duplicate-basename decision from step 1.

## 4. Copy pictures and default assets

Pictures follow the same pattern but run against the `eshop-pictures` container. Copy the entire
`Pics/` directory, then stage any custom catalog images that operators maintain outside of source
control.

```powershell
$picDest = "https://$($env:ESHOP_STORAGE_ACCOUNT).blob.core.windows.net/eshop-pictures?$env:ESHOP_PICS_SAS"
Get-ChildItem '\\fileserver\eshop\Pics' -File | ForEach-Object {
    azcopy copy $_.FullName "$picDest/$($_.Name)" --overwrite=ifSourceNewer --check-length=true
}
```

Re-run the copy if new catalog customizations are uploaded before the cutover. The adapters
intentionally keep overwriting the same basename so catalog edits continue to work after Core
takes traffic.

## 5. Verification

1. **List ordering:** `az storage blob list` (or Storage Explorer) should return sorted document
   names. Spot-check upper/lower-case scenarios and Windows/Linux path inputs (e.g., uploading
   from `c:\temp\alpha.txt` and `/var/tmp/beta.txt` should both surface as `alpha.txt`,
   `beta.txt`).
2. **Checksum comparison:** For each directory, compute SHA256 hashes before and after transfer.

   ```powershell
   Get-ChildItem '\\fileserver\eshop\documents' -File |
     Get-FileHash -Algorithm SHA256 |
     Export-Csv .\document-hashes.csv -NoTypeInformation
   # After upload:
   az storage blob directory download ... --include-metadata --recursive
   Get-ChildItem .\downloaded-docs -File | Get-FileHash -Algorithm SHA256
   ```

3. **HTTP verification:** Use `curl`/`Invoke-WebRequest` against the blob endpoints or the ASP.NET
   Core `/documents/download?filename=<file>` and `/items/<id>/pic` routes to confirm:
   - Document downloads now send `Cache-Control: no-store` so clients always re-fetch freshly
     overwritten blobs.
   - Catalog picture responses return the expected MIME type derived from either blob metadata or
     the file extension.
4. **Default picture coverage:** Ensure `dummy.png` plus `1.png`–`12.png` exist in the pictures
   container; `PicController` does not invent a fallback.

Record any missing credentials as blockers in the execution report; do not claim verification
without a successful HTTP round-trip.

## 6. Cutover and rollback plan

1. Continue dual-writing to the UNC share until just before routing traffic to ASP.NET Core.
2. Run a **final non-destructive sync** (steps 3–4) immediately before cutover so documents added
   during the migration window land in the blobs.
3. Stop the legacy host’s document uploads only after Core is confirmed healthy. Keep the source
   share read-only until operators are confident no rollback is required.
4. Rollback procedure: point the ASP.NET Core host back at the UNC share snapshot, re-run the last
   AzCopy sync into a **new** staging container, validate hashes, then switch configuration to the
   staging container. Do not delete blobs or the original share during rollback—the adapters rely
   on overwrite semantics rather than deletions.

This plan keeps both hosts compatible during the side-by-side window while giving operators a
repeatable, audited migration script.
