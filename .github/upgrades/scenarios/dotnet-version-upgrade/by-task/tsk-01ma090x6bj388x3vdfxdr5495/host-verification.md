# Reproducible host verification (not a completed service receipt)

Run from the repository on Windows and on a **real Linux .NET 10 runner**. A
Windows `-r linux-x64` publish is not a Linux build/test/boot. Use only an
explicitly authorized disposable SQL Server, cache, Identity schema, Blob
containers and Service Bus queue. Do not use production credentials or let
fixtures choose/create resources on a shared server without authorization.

Record commit/SDK/OS, UTC run ID, exact SQL database/table/container/queue names,
publish hashes, URLs, commands/exit codes, sanitized logs/TRX and cleanup results.
Keep secret values out of those records. Use the configuration keys in
[production-handoff.md](production-handoff.md); all real-service runs use
`Catalog__UseMockData=false`. Obtain SQL/cache/Identity provisioning approval and
the [database admission receipts](task.md) first.

## Build, tests and publish

Targeted commands on each platform:

```text
dotnet --info
dotnet build eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj -c Release
dotnet test eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj -c Release --no-build --logger trx --results-directory artifacts/host-tests
dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release --self-contained false -o artifacts/core-publish
```

For service-independent error regressions use
`--filter FullyQualifiedName~ProductionErrorPipelineTests`; these exercise the
real compiled error controller/Razor and antiforgery filter with a test-only
throwing pipeline, **not** backing-service compatibility.

`--filter FullyQualifiedName~ProductionEntryPointTests` additionally boots
the actual `Program` in Production through WebApplicationFactory. It uses
mock catalog only to avoid initialization, an invalid SQL cache keyword that
fails locally without accessing a server, and generated private test PFX files.
It verifies outage/error re-execution and protected-key readability after
certificate rotation/restart (including the expected failure after removing the
old private certificate). These focused tests do not prove real-service parity.

The generic `HostApplicationFactory` uses mock catalog, SQLite Identity and
in-memory Blob adapters, but a real SQL cache. Its passing tests are not real
catalog/queue/Blob proof. Set `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` to an
authorized server for unique `eshop_session_<guid>` databases. The current
Windows fixture otherwise attempts LocalDB `eShopSession`; do not rely on or
auto-install that on a shared runner. Linux requires the explicit SQL setting.
The latest inherited run also exposed a placeholder cache-configuration failure;
record it if reproduced, not as successful persistence.

`Storage.AzureBlobStorageHostTests` additionally needs
`ESHOP_BLOB_CONNECTION_STRING`; its unique containers are test-owned, but mock
catalog composition is still not the actual full-service host.
`IdentitySqlCompatibilityTests` currently requires Windows LocalDB `eShopIdentity`
and may install/start it: run only on an approved isolated Windows runner.
Do not interpret its Linux inconclusive result as hash compatibility.

After **Wave 3 original Test conversion and intentional rollback isolation**,
parent final validation must separately run exactly on both platforms:

```text
dotnet build eShopLegacyMVC.sln
dotnet test eShopLegacyMVC.sln --logger trx --results-directory {results}
```

Do not mark those gates passed until they finish; do not remove meaningful
tests to bypass provider failures or interrupted/missing results.

Windows rollback (resolve VS MSBuild with web application targets; do not use
portable `dotnet build` for the WAP):

```text
msbuild eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false
msbuild eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj /t:Package /p:Configuration=Release /p:PackageLocation=<absolute-test-owned-rollback-zip> /nodeReuse:false
```

Inspect the package's `Global.asax`, Web.config, Razor/static content and
System.Web MVC5/OWIN/Identity/EF6 dependency binaries/redirects. Keep net472
libraries and packages. Build/package does not prove IIS loading: deploy to an
isolated IIS application and exercise catalog, authentication and assets.
The rollback references now match the shared net472 dependencies, including
Buffers/Memory 4.0.5.0, Bcl.AsyncInterfaces 10.0.0.0, Tasks.Extensions 4.2.4.0
and DiagnosticSource 8.0.0.1, with matching adapter binding redirects. The final
package retains one MSB3247 recommendation for System.ValueTuple 4.0.5.0;
the shared package intentionally selects the Framework-provided assembly on
net472, rather than a copied DLL. Do not add an unverified redirect or remove
Framework compatibility to hide this warning. Verify the remaining binding
and complete application loading on the isolated IIS runner.

### This revision's Windows evidence

With .NET SDK 10.0.405, the focused
`ProductionErrorPipelineTests|ProductionEntryPointTests` run passed **5/5**
(no skips). The approved shared `BrandExportContentBuilderTests` passed **4/4**
on net472 (no skips). The modern host Release build passed with zero warnings/
errors and Release publish exited 0. The final Windows rollback solution build
passed with 13 warnings and zero errors; packaging passed with one warning and
zero errors. The solution's remaining warnings include retained package
advisories and original Test reference conflicts, which Wave 3 still owns.

The final package contains MVC 5.2.7.0, OWIN 4.2.2.0, Identity 2.0.0.0 and EF6
6.0.0.0 binaries, legacy configuration/views/assets, and the corrected shared
dependency versions. A disposable Framework AppDomain using the package's
`bin` and extracted runtime redirects loaded all types from Common, Utilities
and the rollback host and produced the exact approved brand JSON. That is a
package loading/serialization probe, **not** IIS or backing-service verification.

Retained run outputs under the sandbox's promoted `artifacts/` directory are
`test-production-pipeline.log`, `production-pipeline-tests/*.trx`,
`test-brand-net472.log`, `brand-net472-tests/*.trx`,
`build-modern-final.log`, `publish-modern-final.log`,
`build-rollback-final.log`, `package-rollback-final.log`,
`rollback-assembly-probe.log`, `RollbackAssemblyProbe.cs`,
`modern-publish/` and `rollback-final.zip`. The production test results directory
also contains an earlier failed rotation assertion: the final passing run uses
a fresh host after key creation, avoiding the old provider's cached ring.
No Linux run, full real-service host run, IIS smoke, or exact parent full-solution
gate is claimed. No shared services, IIS configuration or production resources
were created or changed to obtain these results.

## Boot the actual published entry point

Provision the catalog via the SQL-first owner, cache via its provisioner, and
the separately approved Identity fixture; stage `Setup` CSV/ZIP and default/
migrated pictures. Inject production service settings, durable protected keys,
and an HTTPS certificate. Confirm the service identities can use all resources.
From `artifacts/core-publish`, run the **actual** executable:

```text
dotnet eShopLegacyMVC.dll
```

Run this bounded verification host in a dedicated terminal/process, retain its
sanitized log and PID, and stop that exact PID when finished. Do not modify a
shared IIS/site/service configuration or leave a detached verifier running.
Use the approved HTTPS URL (`base` below); the certificate must validate, not
`curl -k`. Windows uses `curl.exe`, Linux uses `curl`.

```text
curl --fail-with-body --silent --show-error "$base/health"
curl --fail-with-body --silent --show-error --cookie-jar client-a.cookies "$base/catalog?pageSize=2&pageIndex=0" --output catalog.html
curl --fail-with-body --silent --show-error --cookie client-a.cookies --cookie-jar client-a.cookies "$base/aspnet-session" --output session.html
curl --fail-with-body --silent --show-error --cookie client-a.cookies --cookie-jar client-a.cookies "$base/documents" --output documents.html
curl --fail-with-body --silent --show-error --cookie client-a.cookies --cookie-jar client-a.cookies "$base/Account/Login" --output login.html
```

Require a listening process, HTTP status/body checks and corresponding correlated
logs. `/health` returns a lightweight status; it is **not** a SQL/Blob/queue
readiness claim. The catalog, session and documents requests plus a successful
queue send and SQL-backed login are required readiness evidence. A failed
request/startup blocks the run; preserve the error and service outage.

## HTTP form recipe and catalog/queue exercises

GET the form using the same cookie jar before **every** POST. Extract its
`__RequestVerificationToken` hidden input (not a stale token from another client).
For PowerShell, after GET `form.html`:

```powershell
$base = $env:ESHOP_VERIFY_BASE_URL
$token = [regex]::Match((Get-Content form.html -Raw), 'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
if (-not $token) { throw 'Antiforgery token missing' }
```

On Linux set `base="$ESHOP_VERIFY_BASE_URL"` and extract the same hidden field,
e.g. `token=$(sed -n 's/.*name="__RequestVerificationToken"[^>]*value="\([^"]*\)".*/\1/p' form.html)`;
require it to be nonempty. If markup changes, use an HTML parser; never bypass
antiforgery. Keep jars/form files private and delete them after verification.

1. GET `/`, `/Catalog/Index`, `/catalog`, `/api`, `/api/brands`,
   `/items/<existing-id>/pic` and static CSS/JS/images; verify redirects/routes,
   media types, order and browser navigation/validation with en-US culture.
   Request page size 2, indices 0/1 and compare row counts/order/total.
2. GET `/catalog/create` as `form.html`. POST a unique
   `verify-<runid>` item using valid lookup IDs from the **test** database:

```text
curl --silent --show-error --cookie client-a.cookies --cookie-jar client-a.cookies --dump-header create.headers --output create.body --data-urlencode "__RequestVerificationToken=$token" --data-urlencode "Name=verify-<runid>" --data-urlencode "Description=verification" --data-urlencode "Price=12.50" --data-urlencode "PictureFileName=dummy.png" --data-urlencode "CatalogTypeId=<type-id>" --data-urlencode "CatalogBrandId=<brand-id>" --data-urlencode "AvailableStock=1" --data-urlencode "RestockThreshold=0" --data-urlencode "MaxStockThreshold=10" --data-urlencode "OnReorder=false" "$base/catalog/create"
```

3. Assert redirect and query SQL by that exact name; record the persisted ID and
   decimal value. In Azure Portal Service Bus Explorer for the **isolated test
   queue**, **peek** the corresponding message, select by `catalogItemId`, and
   retain subject, ContentType and sanitized body. Require subject
   `New catalog item`, `application/json`, and matching persisted item fields/ID.
   Payload is JSON, not byte-compatible MSMQ XML; no exactly-once guarantee.
   The actual adapter's serialization is the baseline, not global MVC defaults.
4. Edit via `/catalog/edit/<id>` with token and matching `Id`; verify SQL/details.
   Repeat invalid-name/price/lookup input and missing-token POST: require
   validation/400 with no row mutation or message. Delete via the rendered delete
   form for that exact ID and verify SQL/404. Never delete by a broad name prefix.
5. **Failed save before publish:** the test DBA installs a uniquely named trigger
   in the disposable catalog database that throws only for the exact new
   `verify-failed-save-<runid>` name. POST it, require explicit HTTP 500/error log,
   no SQL row and no matching message. Remove that exact trigger in `finally`;
   never change production/shared constraints or stop a shared SQL service.
6. **Saved but failed publish:** for a second test-owned host/queue policy, revoke
   only that test policy's Send permission (or use a valid unavailable test queue).
   POST another unique valid item. Require its SQL row to persist, redirect to
   details and the explicit publish-failure notice/log, and no received message.
   Restore the test policy and verify sends with another uniquely named item.
   There is currently **no** existing-item resend action in the details view,
   despite the feature's notice suggesting a retry there. Record that limitation;
   recovery of the saved item's missing message requires an approved operator
   procedure/consumer reconciliation. Never retry the original create blindly
   or promise exactly-once delivery.

## Documents, pictures and consumer export

GET `/documents/upload` as `form.html`, refresh token, and upload a uniquely named
small fixture:

```text
curl --silent --show-error --cookie client-a.cookies --cookie-jar client-a.cookies --dump-header upload.headers --output upload.body --form "__RequestVerificationToken=$token" --form "files=@fixture.txt;filename=verify-<runid>.txt;type=text/plain" "$base/documents/upload"
curl --fail-with-body --silent --show-error --cookie client-a.cookies "$base/documents" --output documents.html
curl --fail-with-body --silent --show-error --cookie client-a.cookies --dump-header download.headers "$base/documents/download?filename=verify-<runid>.txt" --output downloaded.txt
```

Require redirect/listed sorted basename, attachment name, exact bytes/SHA256,
`text/plain` and no-store. Change fixture bytes and upload the **same** basename:
download again and require the new hash (not cached bytes). Also test path
normalization/collisions and traversal rejection using disposable fixtures.
Use `Get-FileHash -Algorithm SHA256` on Windows or `sha256sum` on Linux; compare
source, Blob export and HTTP download hashes/lengths, not only transfer exit code.

Transfer/default/custom picture winners according to the retained
[Blob migration handoff](../tsk-01ma090x6bj388x3vdfxdr5492/blob-storage-migration.md).
Set a test item's PictureFileName to each selected basename; GET its named
`/items/<id>/pic` route and compare bytes/MIME. Verify migrated file, `dummy.png`,
numbered default and ZIP custom entry. Missing blob/item must return explicit
404, not a synthetic image. Record case/basename collision decisions.

```text
curl --fail-with-body --silent --show-error --cookie client-a.cookies --dump-header files.headers "$base/api/files" --output files.json
curl --fail-with-body --silent --show-error --cookie client-a.cookies --dump-header files-v1.headers "$base/api/v1/files" --output files-v1.json
```

Compare byte hashes and header `X-eShopLegacy-BrandExport-Version: v1` on both.
Require UTF-8 `application/json`, root array and exact PascalCase `Id`/`Brand`,
including empty and non-ASCII fixtures; no envelope/camelCase change. Run the
consumer-approved fixture from
`eShopLegacy.Shared.Tests/BrandExportContentBuilderTests.cs` and
`eShopLegacyMVC.Test/Controllers/FilesControllerExportTests.cs` against the
captured payload shape. The retained approval is
[brand-export-contract.md](../tsk-01m9ssczg0j313cg59bcrtpjzn/brand-export-contract.md),
question `art_01M9SVAJNDQ8KNKGCQRH87HKCW`; source tests are not new consumer runtime
receipts. Archive the actual consumer comparison separately.

## SQL session and active authentication

Use `/aspnet-session` rendered form with token and its `DemoItem.*` field names.
Save a unique value; require successful HTTP response and SQL cache payload/expiry
inspection. Record exact newly created SQL IDs in the dedicated test cache table,
`ExpiresAtTime` and sliding duration. Metadata MachineName/SessionStartTimeUtc
must remain the initial values on later requests, not the current instance.

Use a **second cookie jar** client-b to save another value; prove isolation in UI
and SQL. Restart the actual Core process using the same keys/discriminator/
certificates/cache, reuse client-a cookies and require its DemoItem and unchanged
metadata. Boot a second instance with the same settings and repeat. Run a separate
test host with `Session__IdleTimeoutMinutes=1`, avoid requests for over one minute,
and verify new metadata/absent DemoItem plus SQL expiry; do not require the session
cookie/cache ID to rotate. Cookies can outlive expired rows.

Test invalid input and missing-token POST without replacing stored DemoItem.
For outage tests change only a test-owned cache table/credential or use the
disposable trigger pattern in
`eShopLegacyMVC.Host.Tests/Session/SqlServerSessionTests.cs:249`.
Require load failures to surface as 500 and, on an already loaded session,
failed `Value` update to surface without success or changed DemoItem. Restore
the exact table/trigger/credential; do not stop shared SQL or report a memory
fallback as persistence. Run `--filter FullyQualifiedName~SqlServerSessionTests`
with the approved SQL endpoint and retain row/expiry TRX output.

In a browser/cookie jar, register a unique test email at `/Account/Register`
using a test password meeting the original policy, token and confirmation.
Verify duplicate/policy validation, successful/failed login, local-return-url
restriction, remember-me persistence, claims/roles at `/UserInfo/Index`,
anonymous challenge and token-protected LogOff. Use a legacy-hashed fixture
account; compare stored hash/roles/schema before and after Core sign-in.
Register through Core and verify its hash with the retained legacy verifier.

For security stamp, update **only the test account's** stamp under the test
provisioning identity, retain its old cookie, wait beyond the production
30-minute validation interval and require rejection. Do not assume a restart
forces immediate stamp validation; unit fixtures' zero interval is not a
production setting. Save sanitized status/claims results, not passwords/hashes.

## Retained evidence and gaps

| Requirement | Retained evidence address / limitation |
| --- | --- |
| Catalog populated/fresh/repeated/overlap | `eShopLegacy.Shared.Tests/Catalog/Integration/CatalogIntegrationTests.cs`: `Deployment_preserves_populated_catalog_data`, `Default_initialization_is_idempotent_and_concurrent_safe`, `Custom_initialization_is_repeatable_without_duplicates`, `Interleaved_writers_allocate_unique_ids_and_resume_after_restart`. Docker SQL fixture in `CatalogIntegrationInfrastructure.cs`. These are implemented probes; no passing actual SQL run receipts were handed to this session (`get_prerequisite_findings` returned zero sources). Retrieve producer receipts or rerun on an approved runner; do not invent a pass. |
| Catalog ownership and seed semantics | Retained `../tsk-01m9ssczg0j313cg59bcrtpjzr/catalog-sequencing-and-initialization.md`. Reuse SQL-first owner, but its in-memory-only acceptance and proposed eventual EF6 removal are superseded by real-service gates and retained rollback. |
| Auth hash/schema | `../tsk-01ma090x6bj388x3vdfxdr5494/identity-authentication.md`, sibling `identity-schema-fingerprint.txt`, and `eShopLegacyMVC.Host.Tests/IdentitySqlCompatibilityTests.cs:35,63,87,115`. The document records producer compatibility scenarios and captured schema; no passing TRX receipt was available here. Keep the fingerprint and obtain/rerun Windows SQL hash proof. |
| Session | `../tsk-01ma090x6bj388x3vdfxdr5493/task.md` records the answered SQL-infrastructure deferral to final validation (2026-12-16 22:46:19 UTC), not passing SQL evidence. Current fixtures' LocalDB fallback differs from its earlier instructions; use an explicit approved endpoint. |
| Previous composition | validation `art_01MA1HXBQ66972B42FH9MMAF01` v6 and test report `art_01MA1GW939WNSGM6NWGNGNCAHV` v5: Windows publish/build evidence; SQL-placeholder failure and interrupted solution tests; Linux/services/IIS not verified. These results are not fixed by a planned checklist. |

Rerun affected service flows after composition changes; carry old receipts
unchanged with their commit/configuration/limitations, never relabel them as this
revision's verification. Provider factory tests do not replace this actual
entry-point procedure.

## Exact cleanup and stop conditions

Maintain a manifest of exact created databases, tables/triggers, account/item
IDs, Blob names/containers, queue/policy and verifier PIDs. In `finally`, stop
only those processes, restore temporary outage settings, drop only generated
test databases/triggers, delete only recorded test users/items/blobs and complete
only matching messages in the test queue. Delete an entire container/queue only
if it was created for and exclusively owned by this run; never purge shared
queues or recursively delete a source share. Verify objects are gone and record
cleanup failures. Protect/remove cookie jars, tokens and secret-bearing scratch
files. Preserve sanitized logs/manifests/results.

Missing credentials, unavailable platform/SQL/cache/Blob/Service Bus, skipped
fixtures, unknown schema owner, failed backups/PITR or unverified storage sync
all block parity/cutover. Record them explicitly. No automatic cutover follows
from these commands.
