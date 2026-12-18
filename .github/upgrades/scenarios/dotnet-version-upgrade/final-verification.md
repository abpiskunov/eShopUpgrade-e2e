# Final verification status — 18 Dec 2026

## Scope, revision, SDK
- **Repository/branch:** `rep_01M9S8PHQ4KQVX92JFA3TW5RFD` (`abpiskunov/eShopUpgrade-e2e`), branch `studio/3yja5x9a/skf2vpww-3`, diff target `origin/main`.
- **Commit under test:** `68837b9` (HEAD on 18 Dec 2026).
- **Target framework:** .NET 10 (LTS) per work-item scenario answer.
- **Pinned SDK:** `global.json` locks SDK 10.0.405 with `latestFeature` roll-forward; every command below resolved that SDK.
- **dotnet --info (Windows):** Microsoft .NET SDK 10.0.405 on Windows Server 2022 Datacenter (win-x64 RID). Output stored in `../artifacts/final-verification/windows-20261218/dotnet-info.txt` (SHA256 `3DCDBA7CF3AB4D81B29AE37927842AC6F11A2202B0061CEFB5A24550AB99E694`).
- **Run IDs:** `eshop-final-win-20261218-01` (Windows). No Linux run completed—no authorized Linux .NET 10 runner or secret bundle was available.

## Platform & scenario matrix
| Platform | `dotnet restore/build/test eShopLegacyMVC.sln` | `check-required-integrations.ps1` | Required host flows (`host-verification.md`, document/blob/picture, brand export replay, SQL session/cache, seeding matrix, consumer replay) | Status |
| --- | --- | --- | --- | --- |
| Windows | ✅ `dotnet restore`, `dotnet build`, `dotnet test --logger trx --results-directory ../artifacts/final-verification/windows-20261218/trx` all exited 0 using SDK 10.0.405. 222 tests passed; 46 remained `NotExecuted` because Azure Service Bus, Blob, SQL cache/session credentials were not available. | ❌ `powershell -NoProfile -ExecutionPolicy Bypass -File ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory ../artifacts/final-verification/windows-20261218/trx` exited 1. The script listed nine specific tests (catalog CRUD + queue, Blob endpoints, SQL session, Service Bus publisher, SQL cache) still `NotExecuted` in the recorded TRX. | 🚫 Not run. Real-service host flows, document/picture checks, `/api` brand export replay, SQL session/cache persistence, seeding matrix and consumer replay remain unexecuted because no Azure/SQL/Service Bus test resources were provisioned. | Windows readiness **blocked** pending a full secret-backed rerun. |
| Linux | 🚫 Not run (no runner + no secrets). | 🚫 Not run. | 🚫 Not run. | Linux readiness **unverified**. |

## Windows evidence (`eshop-final-win-20261218-01`)
### Commands & exit codes
1. `dotnet --info` → exit 0 (log & hash listed above).
2. `dotnet restore eShopLegacyMVC.sln` → exit 0 with three warnings captured in `../artifacts/final-verification/windows-20261218/dotnet-restore-rerun.txt` (SHA256 `E8B9C8E1107CE071D1338BFDA42513644ABADB1D8947604CD831AA3B773473F3`):
   - `NU1903` `Newtonsoft.Json` 12.0.3 (GHSA-5crp-9r3c-p9vr).
   - `NU1902` `AngleSharp` 1.1.1 (GHSA-pgww-w46g-26qg).
   - `NU1903` `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 (GHSA-2m69-gcr7-jv3q).
   These advisories pre-date this run and belong to prior mitigation waves.
3. `dotnet build eShopLegacyMVC.sln` → exit 0. Console output repeated the restore advisories and emitted the analyzer warnings called out in the `test_diff` artifact (`CS8602`, `ASPDEPR004`, `ASPDEPR008`, `SYSLIB0060`); no new warning categories appeared beyond those known items.
4. `dotnet test eShopLegacyMVC.sln --logger trx --results-directory ../artifacts/final-verification/windows-20261218/trx` → exit 0. TRX files per assembly/TFM are enumerated below.
5. `powershell -NoProfile -ExecutionPolicy Bypass -File ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory ../artifacts/final-verification/windows-20261218/trx` → exit 1 because the following nine required tests were `NotExecuted`:  
   - `eShopLegacyMVC.Host.Tests.Catalog.CatalogIntegrationTests.Catalog_Create_WithRealProviders_PublishesAndPersists`  
   - `eShopLegacyMVC.Host.Tests.Catalog.CatalogIntegrationTests.Catalog_Create_InvalidPayload_DoesNotPublishToServiceBus`  
   - `eShopLegacyMVC.Host.Tests.Catalog.CatalogIntegrationTests.Catalog_Create_WhenPublishFailsAgainstRealServiceBus_ShowsErrorOnDetails`  
   - `eShopLegacyMVC.Host.Tests.Storage.AzureBlobStorageHostTests.DocumentsEndpoints_WorkAgainstRealAzureBlobStorage`  
   - `eShopLegacyMVC.Host.Tests.Session.SqlServerSessionTests.Session_MetadataPersistsAcrossInstancesAndRequests`  
   - `eShopLegacyMVC.Host.Tests.Session.SqlServerSessionTests.Session_RetainsDemoItemAcrossHostRestart`  
   - `eShopLegacy.ProviderIntegrationTests.ServiceBusIntegrationTests.CatalogItemPublisher_SendsAndReceivesMessage`  
   - `eShopLegacy.ProviderIntegrationTests.AzureBlobIntegrationTests.DocumentStorage_RoundTripsBytesAndOverwrite`  
   - `eShopLegacy.ProviderIntegrationTests.SqlServerCacheIntegrationTests.SqlServerCache_SlidingExpirationExpiresWithoutRefresh`  
   The failure transcript lives in `../artifacts/final-verification/windows-20261218/check-required-integrations.txt` (SHA256 `CFD025C82CBD578050EB986E28C06AABE2CF04ACF2F858FCA2113ADDE46AC682`).
6. `.tools/nuget.exe restore eShopLegacyMVC.Legacy.sln -SolutionDirectory .` → exit 0.
7. `msbuild eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false` → exit 0 with a single retained warning `MSB3247` (System.ValueTuple binding redirect). Log: `../artifacts/final-verification/windows-20261218/msbuild-eshoplegacymvc-legacy-release.log` (SHA256 `B7A5E26C3B56D57DB774F79DF2055C9598085EB4EFC629AFBA0477501414F55B`).
8. `dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o ../artifacts/final-verification/windows-20261218/publish` → exit 0; `eShopLegacyMVC.dll` hash `6A956B2C50D015CD6D819C5C86C5B62025B90FDD9C84145595568E5874F5167D`.

### Windows solution test counts (dotnet test eShopLegacyMVC.sln)
| Assembly (TFM) | Total | Passed | NotExecuted | Notes |
| --- | --- | --- | --- | --- |
| eShopLegacy.ProviderIntegrationTests (net10.0) | 7 | 0 | 7 | Service Bus / Blob / SQL cache fixtures skipped without secrets. |
| eShopLegacy.Shared.Tests (net10.0) | 73 | 60 | 13 | Docker SQL/catalog fixtures under `CatalogSchemaDeploymentTests`, `CatalogSequenceAllocationTests`, and `CatalogInitializationServiceIntegrationTests` (e.g., `Deployment_preserves_populated_catalog_data`, `Interleaved_writers_allocate_unique_ids_and_resume_after_restart`, `Custom_initialization_is_repeatable_without_duplicates`) skipped while the SQL Server container was unavailable; no failures. |
| eShopLegacy.ProviderIntegrationTests (net472) | 7 | 0 | 7 | Windows-only legacy provider probes skipped—same missing secrets. |
| eShopLegacy.Shared.Tests (net472) | 55 | 51 | 4 | Windows-only serializer/back-compat coverage; the Docker SQL-backed tests `Legacy_seeder_populates_catalog_tables`, `Legacy_customization_seed_requires_archive_and_rolls_back`, `Legacy_customization_seed_uploads_archive_entries`, and `CatalogSequenceExecutor_supports_schema_qualified_names_and_reports_overflow` skipped when the containerized SQL Server was unavailable. |
| eShopLegacyMVC.Test (net10.0) | 53 | 53 | 0 | Modern SDK-style controller tests covering the migrated MVC host (no new legacy harness). |
| eShopLegacyMVC.Host.Tests (net10.0) | 73 | 58 | 15 | Production entry-point, catalog CRUD, Blob, SQL session tests; service-backed slices skipped without secrets. |
| **Totals** | **268** | **222** | **46** | **0 failures.** |

### TRX artifacts (run-owned `../artifacts/final-verification/windows-20261218/trx`)
| Assembly / TFM | File | SHA256 |
| --- | --- | --- |
| eShopLegacy.ProviderIntegrationTests (net10.0) | `_a1e782224000000_2026-12-18_16_14_58_net10.0.trx` | `1ED9E2B0BF93E478D3E20F6557A3E9C538374EF70DD13A2A34CAB761F22FCAA5` |
| eShopLegacy.Shared.Tests (net10.0) | `_a1e782224000000_2026-12-18_16_14_58_net10.0[1].trx` | `911375E92D1C89A4F475B8B317822E66A7385F0BC5C79FFB49D0A3F56DACB631` |
| eShopLegacy.ProviderIntegrationTests (net472) | `_a1e782224000000_2026-12-18_16_14_59_net472.trx` | `36168DF6C2B2719E4EBB5C87B90DD117BE75EFBF1A5AB7754BF986BFC13CF551` |
| eShopLegacy.Shared.Tests (net472) | `_a1e782224000000_2026-12-18_16_14_59_net472[1].trx` | `4C9C1432258588EA814421C61D5430CA22118EF17FEFC8E61FC3F3B547E2889D` |
| eShopLegacyMVC.Test (net10.0) | `_a1e782224000000_2026-12-18_16_15_01_net10.0.trx` | `442DD211E7691FADCC38F3FDE53C52D1B5CC7D6D47C5B5BA6B9D98053C03586E` |
| eShopLegacyMVC.Host.Tests (net10.0) | `_a1e782224000000_2026-12-18_16_15_07_net10.0.trx` | `DD5E716649D35CA03AB3B7200B542B992B1D7C5C9BCF8E27DA64C03DA477DDFC` |

### Additional artifacts (run-owned `../artifacts/final-verification/windows-20261218`)
| Artifact | Relative path | SHA256 / notes |
| --- | --- | --- |
| dotnet restore log with advisories | `dotnet-restore-rerun.txt` | `E8B9C8E1107CE071D1338BFDA42513644ABADB1D8947604CD831AA3B773473F3`. |
| dotnet --info | `dotnet-info.txt` | `3DCDBA7CF3AB4D81B29AE37927842AC6F11A2202B0061CEFB5A24550AB99E694`. |
| Integration enforcer transcript | `check-required-integrations.txt` | `CFD025C82CBD578050EB986E28C06AABE2CF04ACF2F858FCA2113ADDE46AC682`. |
| Legacy MSBuild log | `msbuild-eshoplegacymvc-legacy-release.log` | `B7A5E26C3B56D57DB774F79DF2055C9598085EB4EFC629AFBA0477501414F55B`. |
| Modern publish output | `publish/eShopLegacyMVC.dll` | `6A956B2C50D015CD6D819C5C86C5B62025B90FDD9C84145595568E5874F5167D`. |

### Observed warnings
- **Modern restore/build/test:** `dotnet-restore-rerun.txt` retains the three NU190x advisories listed under command #2. The associated `test_diff` console transcript (`art_01MA4ZYB55VN9XFF237X74QQZZ`) shows the same analyzer warnings raised during the local build/test run (`CS8602`, `ASPDEPR004`, `ASPDEPR008`, `SYSLIB0060`), so the rerun inherits those known issues even though no new build log was captured beyond the stored restore output.
- **Legacy MSBuild:** Single `MSB3247` binding suggestion for `System.ValueTuple` 4.0.5.0—expected per rollback guidance. No `MSB3277/MSB3245` warnings surfaced in this run.
- **Integration script:** Failure is attributable to the `NotExecuted` service-backed tests listed above; infrastructure (restore/build/test) succeeded.

## Outstanding verification gaps
1. **Linux parity:** No Linux build/test/host evidence exists; runner + secrets still required.
2. **Real-service host verification:** Every scenario described in `host-verification.md`, `production-handoff.md`, `blob-storage-migration.md`, `brand-export-contract.md`, and `regression-prerequisites.md` (catalog CRUD + queue inspection, induced publish failures, `/api/files`+`/api/v1/files` capture & replay, `/items/{id}/pic` variations, SQL session/cache persistence, antiforgery/auth flows) remains **NOT RUN**.
3. **Seeding matrix:** Fresh vs populated SQL databases, `UseMockData`/`UseCustomizationData` permutations, concurrent hosts and hi/lo allocation receipts were not produced. Docker-provisioned SQL fixtures were skipped; reruns must use approved real SQL deployments or refreshed Docker evidence per instructions.
4. **Consumer replay + queue validation:** No Service Bus owner lease, queue inspection, or consumer replay logs exist for this run.
5. **Database admission receipts:** Ops-run catalog DDL ownership, cache schema owner grants, backup/PITR proof and Identity schema owner confirmation were not refreshed for this revision.

Until those gaps are closed on **both** platforms, this repository cannot claim final readiness.

## Required rerun inputs
### Environment prerequisites
Provision disposable, authorized resources per platform and inject:
- `ESHOP_SERVICEBUS_CONNECTION_STRING`, `ESHOP_SERVICEBUS_QUEUE_NAME`, `ESHOP_SERVICEBUS_QUEUE_OWNER`.
- `ESHOP_BLOB_CONNECTION_STRING`, `ESHOP_BLOB_DOCUMENT_CONTAINER`, `ESHOP_BLOB_PICTURE_CONTAINER`.
- `ESHOP_SQLCACHE_CONNECTION_STRING`, `ESHOP_SQLCACHE_SCHEMA`, `ESHOP_SQLCACHE_TABLE`.
- `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` (unique database per run; LocalDB fallback is not acceptable on shared hosts).
- `ESHOP_TEST_RESOURCE_LEASE` for coordinated cleanup.
- Authorized catalog SQL database + credentials (runtime + deployment), cache schema credentials and Identity schema access.
- Real Data Protection key store, HTTPS certificate, and approved Identity fixture.
- Coordinate Service Bus queue usage across **both** OS runs; GitHub-hosted CI only serializes per OS, so human scheduling must keep cross-OS queue access disjoint.

### Commands per platform (Windows and Linux)
```text
dotnet --info
dotnet restore eShopLegacyMVC.sln
dotnet build eShopLegacyMVC.sln
dotnet test eShopLegacyMVC.sln --logger trx --results-directory <abs-results-dir>
pwsh ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory <abs-results-dir>
dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o <abs-publish-dir>
```
Use `pwsh` for cross-platform reruns; the recorded Windows evidence above used `powershell` with identical parameters. Capture sanitized console output, exit codes, TRX, integration-script logs, publish hashes, and any additional build/test transcripts. Keep logs on durable storage (CI artifact or promoted `../artifacts`) and reference them with hashes in this document.

### Windows-only rollback validation
```text
.tools/nuget.exe restore eShopLegacyMVC.Legacy.sln -SolutionDirectory .
msbuild eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false
msbuild eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj /t:Package /p:Configuration=Release /p:PackageLocation=<abs-rollback-zip> /nodeReuse:false
```
These commands require the Visual Studio MSBuild/web targets stack and run only on Windows.

### Host flows to execute (both OSes)
Follow `host-verification.md` end-to-end:
1. Publish and boot the real ASP.NET Core entry point with production-like HTTPS binding, shared Data Protection keys/certificates, approved Identity fixture, and real SQL/Blob/Service Bus resources.
2. Exercise catalog create/edit/delete (valid/invalid inputs, save-before-publish, induced Service Bus failures). Inspect Service Bus queue entries (subject `New catalog item`, catalogItemId, JSON payload) and Blob assets for the created catalog item.
3. Validate document list/upload/download/overwrite semantics, MIME/cache headers, SHA256 round-trips, `/items/{id}/pic` default/migrated/custom ZIP flows, and explicit missing-item 404s.
4. Capture `/api/files` and `/api/v1/files` responses (UTF-8 JSON root array with PascalCase `Id`/`Brand`, `X-eShopLegacy-BrandExport-Version: v1`), replay them via the approved consumer/comparison fixture, and retain the comparison artifacts.
5. Prove SQL session persistence (DemoItem, MachineName, SessionStartTime) across requests, restarts, two Core instances and expiry, including intentional SQL cache failure handling without in-memory fallback.
6. Run the seeding matrix on fresh and populated databases (UseMockData true/false, UseCustomizationData true/false, concurrent hosts, repeated runs). Capture SQL receipts for `Deployment_preserves_populated_catalog_data`, `Default_initialization_is_idempotent_and_concurrent_safe`, `Custom_initialization_is_repeatable_without_duplicates`, and `Interleaved_writers_allocate_unique_ids_and_resume_after_restart`.
7. Maintain sanitized host logs, HTTP traces, SQL/Blob/queue identifiers, cleanup manifests, and consumer replay outputs. Document retained artifact locations/hashes in this file. Do not claim unsupported flows; record blockers explicitly.

## Project inventory & retained legacy surfaces
Only nine `.csproj` files exist in this repository:
| Project | Target frameworks | Notes |
| --- | --- | --- |
| `eShopLegacyMVC/eShopLegacyMVC.csproj` | `net10.0` | Modern ASP.NET Core MVC host. |
| `eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj` | `net10.0` | Production entry-point + integration tests (service-backed when secrets present). |
| `eShopLegacyMVC.Test/eShopLegacyMVC.Test.csproj` | `net10.0` | SDK-style test project that exercises the migrated ASP.NET Core MVC application. |
| `eShopLegacy.Common/eShopLegacy.Common.csproj` | `net10.0;net472` | Shared domain logic bridging modern host and rollback. |
| `eShopLegacy.Utilities/eShopLegacy.Utilities.csproj` | `net10.0;net472` | Shared utilities. |
| `eShopLegacy.Shared.Tests/eShopLegacy.Shared.Tests.csproj` | `net10.0;net472` (net472 only when `$(OS) == Windows_NT`) | Serializer + helper verification; references `Microsoft.NETFramework.ReferenceAssemblies` for the Framework target. |
| `eShopLegacy.ProviderIntegrationTests/eShopLegacy.ProviderIntegrationTests.csproj` | `net10.0` (always), `net472` on Windows | Real Azure Service Bus/Blob/SQL cache fixtures. |
| `eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj` | `net472`, `packages.config` | Approved rollback Web Application; requires VS MSBuild (web targets) and retains MVC5/OWIN/Identity/EF6 packages. |
| `tools/LegacyIdentityVerifier/LegacyIdentityVerifier.csproj` | `net472` | Windows-only Identity rollback verifier. |

No additional `eShopLegacyMVC.Legacy.Test` or `eShopLegacyMVC.Legacy.Identity` projects exist; Windows rollback verification remains in the `eShopLegacyMVC.Legacy` build/publish pipeline plus `tools/LegacyIdentityVerifier`, while `eShopLegacyMVC.Test` covers the migrated ASP.NET Core host only.

## Config & pipeline verification
- `global.json` enforces SDK 10.0.405 with feature roll-forward and prevents unapproved preview SDKs.
- `Directory.Build.props` / `Directory.Packages.props` centrally manage modern package versions while leaving legacy `packages.config` projects untouched, matching the approved rollback strategy.
- `.github/workflows/dotnet-ci.yml` runs `dotnet build eShopLegacyMVC.sln --configuration Release --no-restore` and `dotnet test eShopLegacyMVC.sln --configuration Release --no-build --framework net10.0` on Windows and Linux. These CI jobs provide supplementary signal but **do not** cover the required full restore/build/test matrix or net472 targets from this final validation, so manual reruns remain mandatory.
- `eng/pipelines/check-required-integrations.ps1` is the authoritative enforcement script; its failure in this run is solely due to missing secrets, not tooling errors.

## Known limitations / retained TODOs
- `eShopLegacyMVC.Legacy/Services/FileService.cs` retains the TODO “Switch to `CopyToAsync` when upgrading to .NET 8.” This is an accepted legacy limitation tied to the rollback host’s synchronous file handling.
- Security advisories (`NU1902`, `NU1903`) are inherited; no new advisories were introduced during this final verification attempt.
- No other `TODO`/`STUB` markers were added.

## Evidence index (run-owned `../artifacts/final-verification/windows-20261218`)
| Artifact | Notes |
| --- | --- |
| `trx/` | Contains the six TRX files listed above with their hashes; referenced by the integration enforcer log. |
| `dotnet-restore-rerun.txt` | Capture of restore output and advisory warnings (SHA256 `E8B9C8E1107CE071D1338BFDA42513644ABADB1D8947604CD831AA3B773473F3`). |
| `dotnet-info.txt` | Full `dotnet --info` output (hash listed earlier). |
| `check-required-integrations.txt` | Integration enforcer failure transcript (hash listed earlier). |
| `msbuild-eshoplegacymvc-legacy-release.log` | Legacy solution build log (hash listed earlier). |
| `publish/` | Modern publish output; `eShopLegacyMVC.dll` hash `6A956B2C50D015CD6D819C5C86C5B62025B90FDD9C84145595568E5874F5167D`. |
| Additional artifacts (TRX, logs, publish outputs) will be promoted with the task’s run-owned `artifacts/` directory; reference those durable copies when rerunning. No additional console transcripts were captured during the 18 Dec 2026 run—only the specific logs listed above plus the TRX/publish outputs exist in this directory. |

The studio-managed `test_diff` artifact `art_01MA4ZYB55VN9XFF237X74QQZZ` (commit `1e5ec49850ab8e3eabb5aa378dd9bbc4d7e3aa04`) still records the earlier full CI log set, including warnings (`CS8602`, `ASPDEPR004`, `ASPDEPR008`, `SYSLIB0060`) that predate this run. They remain relevant background until the owner wave resolves them.

### Schema deployment ownership/order
- **Catalog database:** Ops owns `CatalogSchemaDeploymentJob`, which applies additive SQL bundles ahead of binary deployments. Both hosts perform DML only; the legacy EF6 schema initializers remain disabled, while the ASP.NET Core host’s `CatalogInitializationHostedService` still performs DML seeding without calling `Migrate`/`EnsureCreated`.
- **SQL cache / session:** The cache schema is provisioned by the DBA/Ops team, with the application limited to DML. Session databases for tests must be created and dropped by approved automation per run (`ESHOP_SESSION_TEST_SQL_CONNECTION_STRING`).
- **Identity schema:** The Identity schema owner/runbook remains operator-controlled and unconfirmed for this run; the next secret-backed execution must cite the specific owner approval while reusing the sanctioned connection and shared Data Protection keys/certs.
- **Backups / PITR:** Ops retains responsibility for PITR-capable backups prior to catalog deployments; no new receipts were captured in this run and must be refreshed with the next secret-backed execution.

## Admission evidence outstanding
- Ops-run `CatalogSchemaDeploymentJob` receipts, SQL-first additive bundle approval, cache schema owner grants, Identity schema owner confirmation, and PITR/backup evidence were **not** updated for this run. Refresh them alongside the next secret-backed execution.
- No SQL databases, Blob containers, or Service Bus queues were created, so no cleanup receipts exist. Future runs must record creation + teardown proof for every disposable asset.

**Conclusion:** The repository now retains accurate Windows TRX counts, hashes and targeted logs for the 18 Dec 2026 run, but lacks full console transcripts, any Linux evidence, and every mandatory service-backed scenario/admission receipt. Provide the required resources, rerun on both OSes, capture real-service receipts (catalog/queue/blob, `/api` replay, SQL session/cache, seeding matrix, consumer replay, admission evidence), and update this document with those sanitized durable artifacts before claiming final readiness.
