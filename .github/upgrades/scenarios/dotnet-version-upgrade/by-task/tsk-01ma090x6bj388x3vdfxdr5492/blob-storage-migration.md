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
scoped access keys with **read and write** permissions so verification downloads and rollback
syncs can execute. Store the permanent connection strings in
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

### Test validation credentials

Host and provider regression suites exercise the Azure adapters end-to-end. To run the new HTTP
storage tests, set the following environment variable before invoking `dotnet test`:

| Variable | Purpose |
| --- | --- |
| `ESHOP_BLOB_CONNECTION_STRING` | Connection string for an Azure Storage account where disposable containers may be created. |

The host tests create unique containers named `documents-hosttests-<guid>` and
`pictures-hosttests-<guid>`, validate uploads/lists/downloads through the controllers, and delete
those containers during teardown. Provider integration tests additionally require the legacy
`ESHOP_BLOB_DOCUMENT_CONTAINER` and `ESHOP_BLOB_PICTURE_CONTAINER` values for direct adapter
coverage. When these variables are unset the suites mark the Azure scenarios inconclusive so the
test report can record missing credentials as a blocker instead of fabricating a pass.

## 3. Copy documents

Use `AzCopy` (v10+) so every transfer goes over HTTPS and can resume. The adapters flatten paths
to basenames, so drive the copy from the duplicate-reviewed manifest instead of the live share.
After completing step 1, export a `documents-winners.csv` file (columns: `Name`, `FullName`) that
contains exactly one row per basename and points to the approved source path. Then:

```powershell
$docBase = "https://$($env:ESHOP_STORAGE_ACCOUNT).blob.core.windows.net/eshop-documents"
$documents = Import-Csv .\documents-winners.csv
foreach ($entry in $documents) {
    $encoded = [Uri]::EscapeDataString($entry.Name)
    $destination = "{0}/{1}?{2}" -f $docBase, $encoded, $env:ESHOP_DOCS_SAS
    azcopy copy $entry.FullName $destination --overwrite=ifSourceNewer --check-length=true
}
```

The `--overwrite=ifSourceNewer` flag preserves existing blobs when their length and last-write
match, satisfying the “non-destructive” constraint. Log every blob AzCopy overwrites so operators
can match it to the duplicate-basename decision from step 1.

## 4. Copy pictures and default assets

Pictures follow the same manifest-driven pattern but run against the `eshop-pictures` container.
Include the default assets (`dummy.png`, `1.png`–`12.png`) and any catalog customizations in a
`pictures-winners.csv` file, then replay it through AzCopy so duplicate/default selections remain
auditable.

```powershell
$picBase = "https://$($env:ESHOP_STORAGE_ACCOUNT).blob.core.windows.net/eshop-pictures"
$pictures = Import-Csv .\pictures-winners.csv
foreach ($entry in $pictures) {
    $encoded = [Uri]::EscapeDataString($entry.Name)
    $destination = "{0}/{1}?{2}" -f $picBase, $encoded, $env:ESHOP_PICS_SAS
    azcopy copy $entry.FullName $destination --overwrite=ifSourceNewer --check-length=true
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

   $downloadRoot = Join-Path $env:TEMP "eshop-documents"
   $containerUri = "{0}?{1}" -f $docBase, $env:ESHOP_DOCS_SAS
   azcopy copy $containerUri $downloadRoot --recursive
   Get-ChildItem $downloadRoot -File |
     Get-FileHash -Algorithm SHA256 |
     Export-Csv .\document-hashes-after.csv -NoTypeInformation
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

1. Keep the legacy host’s uploads active until just before routing traffic to ASP.NET Core so the
   existing UNC share remains authoritative during verification.
2. Run a **final non-destructive sync** (steps 3–4) immediately before cutover. Re-run duplicate
   detection and regenerate the winners manifest so every basename added since the first snapshot
   is reviewed again; do **not** reuse the earlier manifest. Refresh the blob containers afterward
   and record a “post-sync” hash manifest. There is no dual-write path between the UNC share and
   Blob, so pause document/catalog uploads while exporting this manifest and keep the share
   read-only until the refreshed copy completes.
3. Stop the legacy host’s document uploads only after Core is confirmed healthy. Keep the source
   share read-only until operators are confident no rollback is required.
4. Rollback procedure:
   - Sync **forward** from the blob containers into a quarantine folder on the legacy share using
     the read/write SAS issued earlier (let `$sas` hold that query string):

     ```powershell
     $docContainerWithSas = "{0}?{1}" -f $docBase, $sas
     azcopy sync $docContainerWithSas '\\fileserver\eshop\documents-rollback' --recursive
     ```
   - Validate hashes between the blob export and the quarantine folder to confirm Core-era uploads
     are preserved.
   - Route traffic back to the legacy host while it serves the quarantine (or restored) share.
     Leave the ASP.NET Core host configured for Blob storage; it remains offline during rollback
     and is **not** re-pointed at the UNC share.
   - When traffic swings forward again, first sync from the live share to the blob containers so
     Core resumes with every change written while legacy handled traffic.

Do not delete blobs or the original share during rollback—the adapters rely on overwrite semantics
rather than deletions, and every sync remains additive.

This plan keeps both hosts compatible during the side-by-side window while giving operators a
repeatable, audited migration script.
