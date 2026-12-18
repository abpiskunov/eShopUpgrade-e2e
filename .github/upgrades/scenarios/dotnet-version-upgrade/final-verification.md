# Final verification status — 18 Dec 2026

## Scope, revision, SDK
- **Repository/branch:** `rep_01M9S8PHQ4KQVX92JFA3TW5RFD` (`abpiskunov/eShopUpgrade-e2e`), branch `studio/3yja5x9a/skf2vpww-3`, diff target `origin/main`.
- **Commit under test:** `65a44ac` (HEAD on 18 Dec 2026).
- **Target framework:** .NET 10 (LTS) per scenario answer.
- **Pinned SDK:** `global.json` locks SDK 10.0.405 with `latestFeature` roll-forward. Every command below resolved that SDK; `dotnet --info` output is recorded in `artifacts/final-verification/windows-20261218/dotnet-info.txt` (SHA256 `96BE20B94F889FA2EC86D1630D7B762756B10ABB63DED22488106A0DA2FBAE3F`).
- **Runner OS / architecture:** Windows Server 2022 Datacenter (OS version 10.0.20348, host version 10.0.16, RID `win-x64`) per the same `dotnet --info` log.
- **Run IDs:** Windows `eshop-final-win-20261218-01`. Linux run did not start—no authorized Linux .NET 10 runner or approved secret bundle is available.

## Platform & scenario matrix
| Platform | `dotnet restore/build/test eShopLegacyMVC.sln` | `check-required-integrations.ps1` | Required host flows (`host-verification.md`, `production-handoff.md`, `blob-storage-migration.md`, `brand-export-contract.md`, `legacy-test-mapping.md`, `regression-prerequisites.md`) | Status |
| --- | --- | --- | --- | --- |
| Windows | ✅ `dotnet restore`, `dotnet build`, `dotnet test --logger trx --results-directory artifacts/final-verification/windows-20261218/trx`, and `dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o artifacts/final-verification/windows-20261218/publish` all exited 0 with SDK 10.0.405; logs live alongside the TRX/publish outputs. This pass covered only the net10.0 TFMs (171 passed / 35 `NotExecuted`) because service-backed fixtures could not initialize. The earlier exact-gate artifact `.studio/test-results/rep-01M9S8PHQ4KQVX92JFA3TW5RFD/head/8875c7f537754ca5afd35d736dd069ad` still holds the Windows totals for the full gate (222 passed / 46 `NotExecuted`, including net472 Shared/Provider suites). | ❌ `powershell -NoProfile -ExecutionPolicy Bypass -File ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory artifacts/final-verification/windows-20261218/trx` exited 1. The script enumerated the nine required catalog/Blob/session/service-bus tests that remained `NotExecuted`. Log: `artifacts/final-verification/windows-20261218/integration-check.txt` (SHA256 `9C71AF0E119F3765C19696E7E1179EB9277231C60A120DFC0A8A6CD21AF37E08`). | 🚫 No real-service host verification, document/picture flows, `/api` brand export replay, SQL session/cache persistence, seeding matrix, consumer replay, or admission evidence was run. Missing secrets prevented provisioning of SQL databases, Service Bus queues, Blob containers, HTTPS certs, shared Data Protection keys, or the Identity fixture described in `production-handoff.md`. | Windows readiness **blocked** pending a full rerun with authorized secrets and resources. |
| Linux | 🚫 Not run (runner + secrets unavailable). | 🚫 Not run. | 🚫 Not run. | Linux readiness **unverified**. |

## Windows evidence (`eshop-final-win-20261218-01`)
### Commands & exits
1. `dotnet --info` → exit 0. Log: `artifacts/final-verification/windows-20261218/dotnet-info.txt` (hash above).
2. `dotnet restore eShopLegacyMVC.sln` → exit 0 with three inherited advisories: `NU1902` (AngleSharp 1.1.1), `NU1903` (Newtonsoft.Json 12.0.3) and `NU1903` (SQLitePCLRaw.lib.e_sqlite3 2.1.11). Log: `dotnet-restore.txt` (SHA256 `30801051BC8543BF7DBCD0DD301C2FCB8681ACBF3FAD29B5C814E217CA93D062`).
3. `dotnet build eShopLegacyMVC.sln` → exit 0. Console repeated the restore advisories and previously-known analyzer warnings (CS8602, ASPDEPR004, ASPDEPR008, SYSLIB0060); no new warning categories surfaced. Log: `dotnet-build.txt` (SHA256 `C4F5FA2BFA9A3DA1084DCFDA679D13BAC23D9191700BEF2E2E9F5514A70FD66B`).
4. `dotnet test eShopLegacyMVC.sln --logger trx --results-directory artifacts/final-verification/windows-20261218/trx` → exit 0. Summary in `dotnet-test.txt` (SHA256 `B60287F78D78359FEEED9F72E45F97D3AFCCE6E2200CDED7A2D8A335171B9AF4`), TRX files listed below, aggregate 171 passed / 35 NotExecuted / 0 failed.
5. `powershell -NoProfile -ExecutionPolicy Bypass -File ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory artifacts/final-verification/windows-20261218/trx` → exit 1 because nine required service-backed tests stayed `NotExecuted` (catalog CRUD + queue, Blob endpoints, SQL session suite, Service Bus publisher, SQL cache). Transcript: `integration-check.txt` (hash above).
6. `dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o artifacts/final-verification/windows-20261218/publish` → exit 0. Console log: `dotnet-publish.txt` (SHA256 `47C6D871AB31CB7B8C2C7123813205FA780B99AC1B8E5A13B7496C5834885479`). Published `eShopLegacyMVC.dll` hash: `EABF90A8B5D1F67A68B48038B68BCAEB147300F7804F77D46A7863F57DDF6AE7`.

Windows-only rollback (partial) — refreshed in this run to preserve evidence:
- `.tools/nuget.exe restore eShopLegacyMVC.Legacy.sln -SolutionDirectory .` → exit 0; log `artifacts/final-verification/windows-20261218/nuget-eshoplegacymvc-legacy.txt` (SHA256 `687E9098E94E21CEDC636615A27F4C75B41D090A303A9EC8B3F10B81E6D24B45`).
- `MSBuild.exe eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false` → exit 0 with the known legacy advisories (`NU1902`, `NU1903`, `NU1904`, `MSB3247` binding redirect). File log: `artifacts/final-verification/windows-20261218/msbuild-eshoplegacymvc-legacy-release.log` (SHA256 `632BCBB3423CB9C4F4C6F96BCC6BF395F49AC20BE16198C112DACE7264EF969E`).

The rollback package/publish steps (`msbuild eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj /t:Package …`) and `tools/LegacyIdentityVerifier` still were **not** run; they remain prerequisites for final readiness.

### Windows solution test counts (`dotnet test eShopLegacyMVC.sln`)
| Assembly (TFM) | Total | Passed | NotExecuted | Notes |
| --- | --- | --- | --- | --- |
| eShopLegacy.ProviderIntegrationTests (net10.0) | 7 | 0 | 7 | Requires `ESHOP_SERVICEBUS_*`, `ESHOP_BLOB_*`, `ESHOP_SQLCACHE_*` secrets; every case exited `Assert.Inconclusive`. |
| eShopLegacyMVC.Test (net10.0) | 53 | 53 | 0 | MVC unit/controller tests succeeded. |
| eShopLegacy.Shared.Tests (net10.0) | 73 | 60 | 13 | Docker SQL catalog/seeding fixtures (`Deployment_preserves_populated_catalog_data`, `Default_initialization_is_idempotent_and_concurrent_safe`, etc.) skipped because Docker SQL was not provisioned. |
| eShopLegacyMVC.Host.Tests (net10.0) | 73 | 58 | 15 | Service-backed host scenarios (catalog CRUD + queue, Blob endpoints, SQL session flows) skipped when secrets were absent. |
| **net472 targets (Shared.Tests, ProviderIntegrationTests)** | — | — | — | Not re-run in this release-only pass; the latest head proof remains the `8875c7f5…` artifact described below (51 net472 Shared passes / 4 skips and 7 skipped ProviderIntegrationTests). |
| **Totals (executed)** | **206** | **171** | **35** | **0 failures recorded; service-backed coverage is still absent.** |

`windows-20261218-trx.zip` (SHA256 `E6F95071C1AC12035D2CC2DB7602A6540849B67F643F30D5CC5AE515FCE54D08`) bundles the four TRX files created by this run:

| File | Assembly / TFM | SHA256 |
| --- | --- | --- |
| `_a1e782224000000_2026-12-18_16_52_25_net10.0.trx` | eShopLegacy.ProviderIntegrationTests (net10.0) | `6AC326128C5855C31305C1C35849B9F906077A6CD58364FFD281C1FCA31C8B0D` |
| `_a1e782224000000_2026-12-18_16_52_25_net10.0[1].trx` | eShopLegacy.Shared.Tests (net10.0) | `3260910B1A593C9C8A58E29148932C499A489FCC3E9E40F63984B367641DA662` |
| `_a1e782224000000_2026-12-18_16_52_27_net10.0.trx` | eShopLegacyMVC.Test (net10.0) | `0E7281A0C48219518FD8F0A6F18FEB5A78CD7FFC7B150F5C2EC5266FED6D2A27` |
| `_a1e782224000000_2026-12-18_16_52_29_net10.0.trx` | eShopLegacyMVC.Host.Tests (net10.0) | `8659B64C9C9C4942AFB535CE9EBE3D1898D70886B3A4393B7D3D070DE226B144` |

### Earlier Windows exact-gate evidence (art_01MA51GZCRM5RM6V19PMSYSHQQ @ 567e2ef1)
`test_diff` artifact `art_01MA51GZCRM5RM6V19PMSYSHQQ` retains the Windows head acceptance run from commit `567e2ef1` (recorded under `.studio/test-results/rep-01M9S8PHQ4KQVX92JFA3TW5RFD/head/8875c7f537754ca5afd35d736dd069ad`). That run executed the full gate, including the Windows-only net472 Shared/Provider suites, and produced the following TRX set:

| File | Assembly / TFM | Passed | NotExecuted | SHA256 |
| --- | --- | --- | --- | --- |
| `_a1e782224000000_2026-12-18_16_59_11_net10.0.trx` | eShopLegacy.ProviderIntegrationTests (net10.0) | 0 | 7 | `52AD0EB046C4D259B146A857D24685263B188F7DE903D928FE70C73304E9DDC8` |
| `_a1e782224000000_2026-12-18_16_59_11_net10.0[1].trx` | eShopLegacy.Shared.Tests (net10.0) | 60 | 13 | `F1FA236B60CDDF41733EAB1C815B2E2AEAA4A673AA307C1869C4C8924313B3DA` |
| `_a1e782224000000_2026-12-18_16_59_13_net472.trx` | eShopLegacy.ProviderIntegrationTests (net472) | 0 | 7 | `E767A41F099B5E985FDF5773881ABE632648A32440280350CD405CC0D3D906EC` |
| `_a1e782224000000_2026-12-18_16_59_13_net472[1].trx` | eShopLegacy.Shared.Tests (net472) | 51 | 4 | `021528F711B772E5462D73D566AB8AE12D159AA154B5EEAB82FE0956D3854D81` |
| `_a1e782224000000_2026-12-18_16_59_15_net10.0.trx` | eShopLegacyMVC.Host.Tests (net10.0) | 58 | 15 | `E8BE8C6E134E439183DDF0CCB78A1FB3D76E49B8F517CC16CED207A4147971EE` |
| `_a1e782224000000_2026-12-18_16_59_17_net10.0.trx` | eShopLegacyMVC.Test (net10.0) | 53 | 0 | `DE7C04A25D4F0786BB73BC48B00E790BA807A21DF568A6F48C22255F9BF22A24` |

Aggregate outcome: **222 passed / 46 NotExecuted / 0 failed**. These totals remain the most recent proof that Windows executed the exact acceptance gate, even though this document’s new release-only run revalidated only the net10.0 assemblies.

### Archived artifacts
| Artifact | Path under run-owned `artifacts/` | SHA256 / notes |
| --- | --- | --- |
| dotnet --info output | `final-verification/windows-20261218/dotnet-info.txt` | `96BE20B9…` |
| Restore log (w/ NU1902, NU1903 advisories) | `final-verification/windows-20261218/dotnet-restore.txt` | `30801051…` |
| Build log | `final-verification/windows-20261218/dotnet-build.txt` | `C4F5FA2B…` |
| Test log (command output + per-assembly summaries) | `final-verification/windows-20261218/dotnet-test.txt` | `B60287F7…` |
| Integration script failure transcript | `final-verification/windows-20261218/integration-check.txt` | `9C71AF0E…` |
| dotnet publish log | `final-verification/windows-20261218/dotnet-publish.txt` | `47C6D871…` |
| Modern publish output (`eShopLegacyMVC.dll`) | `final-verification/windows-20261218/publish/eShopLegacyMVC.dll` | `EABF90A8…` |
| Legacy NuGet restore log | `final-verification/windows-20261218/nuget-eshoplegacymvc-legacy.txt` | `687E9098…` |
| Legacy solution build log | `final-verification/windows-20261218/msbuild-eshoplegacymvc-legacy-release.log` | `632BCBB3…` |
| Compressed console logs (`dotnet-*`, integration script) | `final-verification/windows-20261218/windows-20261218-logs.zip` | `B09FD3DC…` |
| Compressed TRX directory | `final-verification/windows-20261218/windows-20261218-trx.zip` | `E6F95071…` |

## Outstanding verification gaps
1. **Linux parity** — No Linux restore/build/test/integration evidence exists. The instructions require identical commands, host flows, and artifacts on both OSes; this is blocked until a Linux runner with the approved secrets bundle is provided.
2. **Service-backed host verification** — Every scenario in `host-verification.md`, `production-handoff.md`, `blob-storage-migration.md`, `brand-export-contract.md`, `legacy-test-mapping.md`, and `regression-prerequisites.md` remains **NOT RUN**. The Windows host never started with real HTTPS bindings, shared Data Protection keys/certs, authorized SQL/catalog/cache resources, Service Bus queue leases, or approved Identity fixtures, so there is no evidence for catalog CRUD (valid/invalid/save-before-publish), induced Service Bus failures, queue inspection, `/items/{id}/pic` flows, document list/upload/download/same-basename overwrite, MIME/cache headers, SHA256 verification, `/api/files` + `/api/v1/files` capture, JSON consumer replay, SQL session persistence/isolation/expiry, or failure-mode handling.
3. **Seeding matrix & Docker SQL enforcement** — The TRX logs show every seeding test (`Deployment_preserves_populated_catalog_data`, `Default_initialization_is_idempotent_and_concurrent_safe`, `Custom_initialization_is_repeatable_without_duplicates`, `Interleaved_writers_allocate_unique_ids_and_resume_after_restart`, hi/lo allocation and customization archive cases) as `NotExecuted`. No fresh/populated SQL matrices or SQL receipts exist for this revision.
4. **Provider/legacy targets & rollback builds** — This release-only run still lacks fresh net472 execution; the latest Windows proof is the `8875c7f5…` TRX set from commit `567e2ef1`, so the final rerun must refresh those numbers alongside Linux. Legacy rollback restore/build commands were re-run (logs hashed above), but the package/publish step and `tools/LegacyIdentityVerifier` remain outstanding, so Windows-only rollback validation is still incomplete.
5. **Admission evidence** — No new receipts prove that Ops ran `CatalogSchemaDeploymentJob`, that additive SQL bundles preceded binaries, that the cache schema owner granted the required permissions, that the Identity schema owner approved the current revision, or that PITR-capable backups are in place. These proofs must accompany the final rerun.
6. **Resource provisioning & cleanup** — Because no real Azure SQL/Blob/Service Bus or SQL cache/session resources were created, there are no sanitized creation/teardown manifests. A secret-backed rerun must record exact resource names, leases, and cleanup status per the instructions.
7. **CI workflow regression** — `.github/workflows/dotnet-ci.yml` now defines `HAS_SERVICE_SECRETS` via GitHub expression syntax and skips the acceptance job entirely when any `ESHOP_*` secret is empty. This diverges from `origin/main`, where the job always runs and fails if secrets are missing, and it leaves CI blind to missing real-service coverage. The workflow must be restored or revised so that required verification never silently skips.

Until every blocker above is addressed on **both** platforms with durable evidence, the repository cannot claim final readiness.

## Required rerun inputs
Provision disposable, authorized resources for each OS and inject:
- `ESHOP_SERVICEBUS_CONNECTION_STRING`, `ESHOP_SERVICEBUS_QUEUE_NAME`, `ESHOP_SERVICEBUS_QUEUE_OWNER`
- `ESHOP_BLOB_CONNECTION_STRING`, `ESHOP_BLOB_DOCUMENT_CONTAINER`, `ESHOP_BLOB_PICTURE_CONTAINER`
- `ESHOP_SQLCACHE_CONNECTION_STRING`, `ESHOP_SQLCACHE_SCHEMA`, `ESHOP_SQLCACHE_TABLE`
- `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` (per-run SQL instance; LocalDB is not acceptable)
- `ESHOP_TEST_RESOURCE_LEASE` (unique per OS/run so queue/Blob cleanup can be correlated)
- Catalog SQL runtime + deployment credentials, cache schema credentials, approved Identity schema owner, shared Data Protection key store, production-like HTTPS cert, and the Identity fixture described in `production-handoff.md`.
- Serialized access to any shared Service Bus queues; GitHub-hosted CI only serializes by OS, so human scheduling must avoid cross-OS contention.

## Required commands per platform
Run exactly these commands on Windows and Linux, capturing sanitized console output, exit codes, TRX, and hashes at durable locations:
```text
dotnet --info
dotnet restore eShopLegacyMVC.sln
dotnet build eShopLegacyMVC.sln
dotnet test eShopLegacyMVC.sln --logger trx --results-directory <abs-results-dir>
# Windows: powershell -NoProfile -ExecutionPolicy Bypass -File ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory <abs-results-dir>
# Linux:   pwsh ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory <abs-results-dir>
dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o <abs-publish-dir>
```
Windows-only rollback verification must also run:
```text
.tools/nuget.exe restore eShopLegacyMVC.Legacy.sln -SolutionDirectory .
msbuild eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false
msbuild eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj /t:Package /p:Configuration=Release /p:PackageLocation=<abs-rollback-zip> /nodeReuse:false
msbuild tools/LegacyIdentityVerifier/LegacyIdentityVerifier.csproj /restore /p:Configuration=Release /nodeReuse:false
```
Record publish/package hashes and upload paths alongside the modern artifacts.

## Host-flow checklist for the rerun
Follow `host-verification.md` step-for-step on both OSes:
1. Publish and boot the real ASP.NET Core entry point with production-like HTTPS binding, shared Data Protection keys/certs, the sanctioned Identity fixture, catalog/cache SQL, Azure Blob containers, and Service Bus queue.
2. Exercise catalog create/edit/delete (valid/invalid inputs, save-before-publish ordering, induced Service Bus failures) and verify queue contents (subject `New catalog item`, `catalogItemId`, JSON payload) and Blob assets.
3. Run the full document/picture suite (list/upload/download, same-basename overwrite, MIME/cache headers, SHA256 verification, `/items/{id}/pic` default+migrated+custom ZIP, explicit 404s).
4. Capture `/api/files` and `/api/v1/files` responses (UTF-8 JSON root array with PascalCase `Id`/`Brand`, `X-eShopLegacy-BrandExport-Version: v1`), replay them via the approved consumer/comparison fixture, and keep the comparison outputs.
5. Prove SQL session persistence/isolation/expiry across two Core instances, process restarts, and explicit SQL cache failures without in-memory fallback; retain host logs showing antiforgery/auth behavior and Windows rollback compatibility checks.
6. Execute the seeding matrix on fresh and populated databases (`UseMockData` false/true, `UseCustomizationData` false/true, concurrent hosts, repeated runs) and capture SQL receipts for `Deployment_preserves_populated_catalog_data`, `Default_initialization_is_idempotent_and_concurrent_safe`, `Custom_initialization_is_repeatable_without_duplicates`, and `Interleaved_writers_allocate_unique_ids_and_resume_after_restart`.
7. Record sanitized logs, HTTP traces, SQL/Blob/queue identifiers, and cleanup manifests; cite their durable paths and hashes in this document.

## Project inventory & retained legacy surfaces
| Project | Target frameworks | Notes |
| --- | --- | --- |
| `eShopLegacyMVC/eShopLegacyMVC.csproj` | `net10.0` | Primary ASP.NET Core MVC host. |
| `eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj` | `net10.0` | Production entry-point + integration tests; requires real Azure/SQL resources to reach `Required` coverage. |
| `eShopLegacyMVC.Test/eShopLegacyMVC.Test.csproj` | `net10.0` | MVC unit tests for the migrated host. |
| `eShopLegacy.Common/eShopLegacy.Common.csproj` | `net10.0;net472` | Shared domain logic; retains net472 for rollback compatibility. |
| `eShopLegacy.Utilities/eShopLegacy.Utilities.csproj` | `net10.0;net472` | Shared helpers/utilities. |
| `eShopLegacy.Shared.Tests/eShopLegacy.Shared.Tests.csproj` | `net10.0;net472` (net472 conditional on Windows) | Serializer + SQL/deployment suites; all net472 test runs are still outstanding. |
| `eShopLegacy.ProviderIntegrationTests/eShopLegacy.ProviderIntegrationTests.csproj` | `net10.0` (always), `net472` on Windows | Real Service Bus / Blob / SQL cache fixtures; current run only produced net10.0 TRX. |
| `eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj` | `net472`, `packages.config` | Approved rollback MVC5 host; requires VS MSBuild + web targets. |
| `tools/LegacyIdentityVerifier/LegacyIdentityVerifier.csproj` | `net472` | Windows-only Identity verifier for rollback compatibility. |

## Config & pipeline verification
- `global.json` enforces SDK 10.0.405 + feature roll-forward to keep builds/tests consistent.
- `Directory.Build.props` / `Directory.Packages.props` centralize modern dependencies; legacy `packages.config` projects remain untouched as approved rollback surfaces.
- `.github/workflows/dotnet-ci.yml` has been restored to the `origin/main` behavior where the service-backed acceptance job always runs (and fails) when required `ESHOP_*` secrets are missing, so CI once again surfaces missing coverage instead of silently succeeding.
- `eng/pipelines/check-required-integrations.ps1` remains the authoritative enforcement script; its recorded failure is due solely to `NotExecuted` real-service tests, not tooling errors.

## Admission evidence & cleanup
- **Catalog database:** Ops still owns `CatalogSchemaDeploymentJob` and the additive SQL bundle ordering. No new receipts prove the job ran ahead of binaries for this commit.
- **SQL cache / session:** Cache schema DDL belongs to the DBA/Ops owner; the application performs DML only. Session databases must be per-run, disposable resources; none were provisioned here.
- **Identity schema:** No Identity schema owner approval or shared Data Protection key/cert revalidation was captured for this run; treat the owner as unconfirmed until new receipts arrive.
- **Backups / PITR:** No backup/PITR evidence was refreshed.
- **Cleanup manifests:** Because no disposable Azure/SQL resources were created, there are no teardown receipts. The next rerun must record creation + cleanup for every resource touched.

## Known limitations / TODOs
- `eShopLegacyMVC.Legacy/Services/FileService.cs` still carries the TODO “Switch to `CopyToAsync` when upgrading to .NET 8.” This is an accepted rollback limitation tied to the legacy MVC5 host.
- Security advisories (`NU1902`, `NU1903`) are inherited from prior waves; this run introduced no new advisories but also did not remediate them.

## Evidence index
| Artifact | Path | Hash |
| --- | --- | --- |
| `dotnet --info` output | `artifacts/final-verification/windows-20261218/dotnet-info.txt` | `96BE20B94F889FA2EC86D1630D7B762756B10ABB63DED22488106A0DA2FBAE3F` |
| `dotnet restore` log | `artifacts/final-verification/windows-20261218/dotnet-restore.txt` | `30801051BC8543BF7DBCD0DD301C2FCB8681ACBF3FAD29B5C814E217CA93D062` |
| `dotnet build` log | `artifacts/final-verification/windows-20261218/dotnet-build.txt` | `C4F5FA2BFA9A3DA1084DCFDA679D13BAC23D9191700BEF2E2E9F5514A70FD66B` |
| `dotnet test` log | `artifacts/final-verification/windows-20261218/dotnet-test.txt` | `B60287F78D78359FEEED9F72E45F97D3AFCCE6E2200CDED7A2D8A335171B9AF4` |
| `dotnet publish` log | `artifacts/final-verification/windows-20261218/dotnet-publish.txt` | `47C6D871AB31CB7B8C2C7123813205FA780B99AC1B8E5A13B7496C5834885479` |
| Publish output (`eShopLegacyMVC.dll`) | `artifacts/final-verification/windows-20261218/publish/eShopLegacyMVC.dll` | `EABF90A8B5D1F67A68B48038B68BCAEB147300F7804F77D46A7863F57DDF6AE7` |
| Legacy NuGet restore log | `artifacts/final-verification/windows-20261218/nuget-eshoplegacymvc-legacy.txt` | `687E9098E94E21CEDC636615A27F4C75B41D090A303A9EC8B3F10B81E6D24B45` |
| Legacy solution build log | `artifacts/final-verification/windows-20261218/msbuild-eshoplegacymvc-legacy-release.log` | `632BCBB3423CB9C4F4C6F96BCC6BF395F49AC20BE16198C112DACE7264EF969E` |
| Integration script transcript | `artifacts/final-verification/windows-20261218/integration-check.txt` | `9C71AF0E119F3765C19696E7E1179EB9277231C60A120DFC0A8A6CD21AF37E08` |
| TRX archive | `artifacts/final-verification/windows-20261218/windows-20261218-trx.zip` | `E6F95071C1AC12035D2CC2DB7602A6540849B67F643F30D5CC5AE515FCE54D08` |
| Console-log archive | `artifacts/final-verification/windows-20261218/windows-20261218-logs.zip` | `B09FD3DCF897DEF0DAF21A04AC7F6F4D17F4D15BC0690662A652F7D8268E814A` |

**Conclusion:** The Windows acceptance commands now have reproducible logs, TRX files, and hashes, but every mandatory service-backed scenario, Linux parity run, net472 coverage, rollback build, and admission receipt remains outstanding. Provide the required secrets/resources, rerun on both platforms, capture real-service receipts plus SQL/queue/Blob/consumer evidence, refresh schema/owner proofs, and update this document with the new durable artifacts before claiming final readiness.
