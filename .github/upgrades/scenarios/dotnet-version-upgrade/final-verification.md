# Final verification status — 18 Dec 2026

## Scope, revision, SDK
- **Repository/branch:** `rep_01M9S8PHQ4KQVX92JFA3TW5RFD` (`abpiskunov/eShopUpgrade-e2e`), branch `studio/3yja5x9a/skf2vpww-3`, diff target `origin/main`.
- **Commit under test:** `8d6b877` (current HEAD while running the commands below).
- **Target framework:** .NET 10 (LTS) per work-item scenario decision.
- **Pinned SDK:** `global.json` locks SDK 10.0.405 with `latestFeature` roll-forward; every command in this document resolved that SDK.
- **dotnet --info (Windows):** Microsoft .NET SDK 10.0.405 on Windows Server 2022 Datacenter (OS version 10.0.20348, RID `win-x64`). Log: `artifacts/final-verification/windows-20261218-02/dotnet-info.txt` (SHA256 `96BE20B94F889FA2EC86D1630D7B762756B10ABB63DED22488106A0DA2FBAE3F`).
- **Run IDs:** Windows `eshop-final-win-20261218-02`. Linux run is still **NOT RUN**—no authorized Linux .NET 10 runner or secret bundle is available.

## Platform & scenario matrix
| Platform | `dotnet restore/build/test eShopLegacyMVC.sln` | `check-required-integrations.ps1` | Required host flows (`host-verification.md`, blob/document/picture, brand export replay, SQL session/cache, seeding matrix, consumer replay, admission receipts) | Status |
| --- | --- | --- | --- | --- |
| Windows | ✅ `dotnet restore`, `dotnet build`, and `dotnet test eShopLegacyMVC.sln --logger trx --results-directory artifacts/final-verification/windows-20261218-02/trx` all exited 0 with SDK 10.0.405. The run produced **222 passed / 46 NotExecuted / 0 failed** across the six TRX files listed below (both net10.0 and conditional net472 assemblies executed; service-backed cases and Docker SQL fixtures remained `NotExecuted`). `dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o artifacts/final-verification/windows-20261218-02/publish` also succeeded. | ❌ `powershell -NoProfile -ExecutionPolicy Bypass -File ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory artifacts/final-verification/windows-20261218-02/trx` exited 1. The script enumerated the nine required catalog/blob/session/service-bus tests that remained `NotExecuted` because the approved Service Bus, Blob, SQL cache/session, and catalog secrets are still unavailable. | 🚫 No production-like HTTPS host boot, catalog CRUD/publish exercises, blob/document flows, `/api/files` + `/api/v1/files` capture, brand-export consumer replay, SQL session persistence/isolation/expiry, UseMockData/UseCustomizationData seeding matrix, Service Bus receipts, SQL admission evidence, or cleanup manifests were executed—the required secrets and fixtures remain missing. | Windows readiness **blocked** pending a secret-backed rerun that covers every mandatory service-backed scenario plus admission receipts. |
| Linux | 🚫 Not run (no Linux runner or secret bundle). | 🚫 Not run. | 🚫 Not run. | Linux readiness **unverified**. |

## Windows evidence (`eshop-final-win-20261218-02`)
### Commands & exits
1. `dotnet --info` → exit 0. Log + hash listed above.
2. `dotnet restore eShopLegacyMVC.sln` → exit 0. Log `dotnet-restore.txt` (SHA256 `D19746DFAD64FAB4F890CE0E86221FFC5DB2EC30C07634BD955AF0DA8929E407`). Known inherited advisories: `NU1902` (AngleSharp 1.1.1), `NU1903` (Newtonsoft.Json 12.0.3), `NU1903` (SQLitePCLRaw.lib.e_sqlite3 2.1.11).
3. `dotnet build eShopLegacyMVC.sln` → exit 0. Log `dotnet-build.txt` (SHA256 `03CC11B2CA9CA78CD1D77908121830EFEF6C2ED6B90B92B3B7BED03D0183ED99`). Warnings match the known advisories plus analyzer warnings (CS8602, ASPDEPR004, ASPDEPR008, SYSLIB0060).
4. `dotnet test eShopLegacyMVC.sln --logger trx --results-directory artifacts/final-verification/windows-20261218-02/trx` → exit 0 with six TRX files (see below). Summary log `dotnet-test.txt` (SHA256 `D1637FAF3F128A04791CAD7ED57C5F349B45F9C30D41C5A865E3A7ADCEB52A3E`). Aggregate **222 passed / 46 NotExecuted / 0 failed**. All secrets-dependent fixtures marked `Assert.Inconclusive` or `NotExecuted`; Docker-backed seeding remains skipped.
5. `powershell -NoProfile -ExecutionPolicy Bypass -File ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory artifacts/final-verification/windows-20261218-02/trx` → exit 1. Transcript `integration-check.txt` (SHA256 `BF4C1E63B4D4899C7C44A2A5246714E7E3C1430FAB0EC0F7D3C2EBFBDA5547D4`) lists the nine required tests that stayed `NotExecuted` (three catalog CRUD/publish flows, Azure Blob document endpoints, two SQL session tests, Service Bus publish, Blob provider round-trip, SQL cache expiry).
6. `dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o artifacts/final-verification/windows-20261218-02/publish` → exit 0. Log `dotnet-publish.txt` (SHA256 `A6EE88256FC739CC36F823C0ACE7A7351089ED311ECD58104DA3873CBB83711A`). Published `eShopLegacyMVC.dll` hash: `45DA02C706A19A9D3061C85F90906394402784577DF1252C28EAC9DE49CFA392`.

**Rollback-only build & tooling**
1. `.tools/nuget.exe restore eShopLegacyMVC.Legacy.sln -SolutionDirectory .` → exit 0 (log `nuget-eshoplegacymvc-legacy.txt`, SHA256 `2FF1611DB79CB1D0675D68122A2D137D48287075A3004902F2CF725A67A61F6D`). Advisories: `NU1902` (jQuery 3.3.1, log4net 2.0.8), `NU1903` (jQuery.Validation 1.17.0, Microsoft.AspNet.Identity.Owin 2.2.3, Newtonsoft.Json 12.0.1), `NU1904` (log4net 2.0.8).
2. `MSBuild.exe eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false` → exit 0 (log `msbuild-eshoplegacymvc-legacy-release.log`, SHA256 `69BE48D54D9BB3A0F591911EC5D613D3616B9431088A96EF64420557F698EF9D`). Expected warnings: jQuery/log4net advisories plus `MSB3247` binding redirect guidance.
3. `MSBuild.exe eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj /t:Package /p:Configuration=Release /p:PackageLocation=artifacts/final-verification/windows-20261218-02/eShopLegacyMVC.Legacy.Release.zip /nodeReuse:false` → exit 0 (log `msbuild-eshoplegacymvc-legacy-package.log`, SHA256 `43969FBED2E0B865067F1BC3568D3ABC4794B923D93BB88867134DD0FC277A05`). Package hash `806EC70B6D13EA64D3F45FB4D2F47E57D4287A33FEF5E669CEFAC1AD1B9CC2A2`; generated `.deploy.cmd` and `.SetParameters.xml` live beside it.
4. `MSBuild.exe tools/LegacyIdentityVerifier/LegacyIdentityVerifier.csproj /restore /p:Configuration=Release /nodeReuse:false` → exit 0 (log `msbuild-legacyidentityverifier-release.log`, SHA256 `B8972DD829F65FD0C24D3F30CABF65542C33ECA6E6EECEF143BD2AA14D86CFA0`). Binary path: `tools/LegacyIdentityVerifier/bin/Release/net472/LegacyIdentityVerifier.exe`.

### Windows solution test counts (`dotnet test eShopLegacyMVC.sln`)
| Assembly (TFM) | Total | Passed | NotExecuted | Notes |
| --- | --- | --- | --- | --- |
| eShopLegacy.ProviderIntegrationTests (net10.0) | 7 | 0 | 7 | Requires `ESHOP_SERVICEBUS_*`, `ESHOP_BLOB_*`, `ESHOP_SQLCACHE_*`; every case logged `Assert.Inconclusive`. |
| eShopLegacyMVC.Test (net10.0) | 53 | 53 | 0 | MVC controller/unit coverage succeeded. |
| eShopLegacy.Shared.Tests (net10.0) | 73 | 60 | 13 | Docker SQL catalog/seeding fixtures skipped because Docker SQL is unavailable. |
| eShopLegacy.ProviderIntegrationTests (net472) | 7 | 0 | 7 | Windows-only net472 coverage executed but skipped for missing secrets. |
| eShopLegacy.Shared.Tests (net472) | 55 | 51 | 4 | Windows-only net472 coverage executed; four hi/lo tests skipped for Docker SQL. |
| eShopLegacyMVC.Host.Tests (net10.0) | 73 | 58 | 15 | Real-service host suites skipped when Service Bus/Blob/SQL credentials were absent. |
| **Totals** | **268** | **222** | **46** | **0 failures recorded; mandatory service-backed flows remain unexecuted.** |

### TRX artifacts (Windows run)
| File | Assembly / TFM | SHA256 |
| --- | --- | --- |
| `_a1e782224000000_2026-12-18_17_13_38_net10.0.trx` | eShopLegacyMVC.Test (net10.0) | `E4CBE751D283E9C39730703FE7A2627B1698785A72C58B3AFF4B6308F8917AF8` |
| `_a1e782224000000_2026-12-18_17_13_38_net10.0[1].trx` | eShopLegacy.Shared.Tests (net10.0) | `F4FD003E0F68296A2DA35E82C036F12A84109EEE4AE89861F464843D4082EF35` |
| `_a1e782224000000_2026-12-18_17_13_40_net472.trx` | eShopLegacy.ProviderIntegrationTests (net472) | `E24A2A0810159851A76F21D0CFB1E780758D06CFF488D1FC211A3146CF5498C0` |
| `_a1e782224000000_2026-12-18_17_13_40_net472[1].trx` | eShopLegacy.Shared.Tests (net472) | `DCA66C5669DF7D297E53CADC10CF7312FFBE6F2251A2A1BB99C80F0D410C16BF` |
| `_a1e782224000000_2026-12-18_17_13_41_net10.0.trx` | eShopLegacy.ProviderIntegrationTests (net10.0) | `F61767A9C099E9472928877415E56DDA0B3B70D75E41578D416EA54DA395E421` |
| `_a1e782224000000_2026-12-18_17_13_49_net10.0.trx` | eShopLegacyMVC.Host.Tests (net10.0) | `4034BD8F2198071B2623B2DA249C771A71E92428D6D1C8C63B15CE77BD9E2EDE` |

The entire TRX directory is archived at `windows-20261218-02-trx.zip` (SHA256 `E1756B516E557073094834C221425DB8F781CF74845CDFB1D293D3216AADC40F`). Console/log files are bundled in `windows-20261218-02-logs.zip` (SHA256 `880C4126334A7E59BCF46D3A19405FAD0BC08142E6E978F5E61B508987CE5680`).

## Outstanding verification gaps
1. **Linux parity** — No Linux restore/build/test/publish/integration receipts exist. Final readiness requires the same commands, TRX, integration enforcement, host flows and admission proofs on Linux.
2. **Service-backed host verification** — All catalog CRUD/publish tests, document/picture operations, `/api/files` & `/api/v1/files` JSON capture, brand-export consumer replay, SQL session persistence/isolation/expiry, antiforgery/Identity proofs, UseMockData/UseCustomizationData seeding matrices, induced Service Bus failures, and queue/blob receipts remain **NOT RUN** because no approved Azure SQL/Blob/Service Bus credentials, SQL cache table, session database permissions, HTTPS certificates, shared Data Protection keys, or Identity fixture were available. Evidence must come from the real ASP.NET Core host following `host-verification.md`, not from skipped unit tests.
3. **Seeding matrix & Docker SQL coverage** — The Docker-based catalog/seeding safeguards (`Deployment_preserves_populated_catalog_data`, `Default_initialization_is_idempotent_and_concurrent_safe`, `Custom_initialization_is_repeatable_without_duplicates`, `Interleaved_writers_allocate_unique_ids_and_resume_after_restart`, hi/lo overflow detection) remain `NotExecuted`. Provide real SQL receipts for fresh versus populated databases, concurrent hosts, customization assets, and hi/lo allocations.
4. **Admission evidence** — No new receipts prove that Ops ran `CatalogSchemaDeploymentJob` ahead of binaries, that the SQL cache schema owner provisioned the table, that the Identity schema owner approved the deployed build, that PITR-capable backups were taken and restored to a recovery server, or that catalog/cache logins have DML-only permissions. These gates block deployment until documented.
5. **Resource provisioning & cleanup** — Because no Service Bus/Blob/SQL resources were created, there are no sanitized creation/deletion manifests. The secret-backed rerun must record the exact lease prefixes, queue/container/blob names, disposable SQL databases, cleanup outcomes, and hashes per the regression prerequisites.
6. **CI parity** — `.github/workflows/dotnet-ci.yml` now runs the service acceptance job on both OSes without guarding on `HAS_SERVICE_SECRETS`, so the workflow will fail (rather than silently skip) when secrets are missing. Keep this behavior; do not reintroduce success-shaped skips.
7. **Secrets still unavailable** — The answers to questions `final-validation-service-credentials` and `linux-runner-access` remain in effect: secrets and Linux capacity are not available yet. Until the owner supplies them, mark those scenarios explicitly as **NOT RUN (resources unavailable)** as done here.

## Required rerun inputs (per OS)
Provision disposable, authorized resources and inject the following variables before re-running on Windows **and** Linux:
- `ESHOP_SERVICEBUS_CONNECTION_STRING`, `ESHOP_SERVICEBUS_QUEUE_NAME`, `ESHOP_SERVICEBUS_QUEUE_OWNER`
- `ESHOP_BLOB_CONNECTION_STRING`, `ESHOP_BLOB_DOCUMENT_CONTAINER`, `ESHOP_BLOB_PICTURE_CONTAINER`
- `ESHOP_SQLCACHE_CONNECTION_STRING`, `ESHOP_SQLCACHE_SCHEMA`, `ESHOP_SQLCACHE_TABLE`
- `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` (SQL Server instance that allows rapid `CREATE/DROP DATABASE`; LocalDB is not supported)
- `ESHOP_TEST_RESOURCE_LEASE` (unique `<owner>-<timestamp>-<os>` string per run so queues/blobs/SQL objects can be correlated and cleaned up)
- Catalog SQL runtime + deployment credentials (`CatalogSchemaDeploymentJob` owner), cache schema provisioning credentials, approved Identity schema owner, shared Data Protection key directory + certificates, production-like HTTPS binding and the Identity fixture from `production-handoff.md`.
- Serialized queue access: the shared Service Bus queue must be reserved per OS/run; GitHub Actions only serializes one OS at a time, so manual coordination is required.

## Required commands per platform
Run exactly these on each OS, capturing full console output, exit codes, TRX and hashes in durable storage:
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
MSBuild.exe eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false
MSBuild.exe eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj /t:Package /p:Configuration=Release /p:PackageLocation=<abs-rollback-zip> /nodeReuse:false
MSBuild.exe tools/LegacyIdentityVerifier/LegacyIdentityVerifier.csproj /restore /p:Configuration=Release /nodeReuse:false
```
Record publish/package hashes, upload paths, and LegacyIdentityVerifier outputs alongside the modern artifacts.

## Host-flow checklist for the secret-backed rerun
Follow `host-verification.md`, `production-handoff.md`, `regression-prerequisites.md`, `brand-export-contract.md`, `legacy-test-mapping.md`, and `blob-storage-migration.md` for both OSes:
1. Publish and boot the real ASP.NET Core entry point with production-like HTTPS, shared Data Protection keys/certs, sanctioned Identity fixture, authorized catalog/cache SQL, Azure Blob containers, and Service Bus queue.
2. Exercise catalog create/edit/delete (valid/invalid inputs, save-before-publish ordering, induced publish failures) and record SQL row IDs plus Service Bus receipts (subject `New catalog item`, catalogItemId, sanitized payload).
3. Execute document list/upload/download and same-basename overwrite flows, verifying MIME, cache headers, SHA256 before/after, and Blob container contents without touching unrelated blobs.
4. Drive `/items/{id}/pic` for default, migrated, and custom ZIP pictures—including explicit missing-id/blob 404s—and prove `/api/files` and `/api/v1/files` return identical UTF-8 JSON arrays with `X-eShopLegacy-BrandExport-Version: v1`. Replay both responses through the approved consumer/comparison fixture and retain the comparison logs.
5. Prove SQL session persistence across requests, process restarts, and two Core instances sharing the same keys/discriminators/cache schema. Demonstrate isolation between separate clients, idle expiry, antiforgery enforcement, and explicit cache failure handling without switching to in-memory session storage.
6. Run the seeding matrix on disposable fresh and populated catalog databases (`UseMockData` false/true, `UseCustomizationData` false/true, repeated starts, concurrent hosts, custom archives). Capture SQL receipts for `Deployment_preserves_populated_catalog_data`, `Default_initialization_is_idempotent_and_concurrent_safe`, `Custom_initialization_is_repeatable_without_duplicates`, and `Interleaved_writers_allocate_unique_ids_and_resume_after_restart`.
7. Record sanitized logs/TRX/HTTP traces/resource identities, plus exact cleanup manifests (queue message IDs completed, blob names deleted, SQL databases dropped). Cite the durable artifact paths and hashes in this file.

## Project inventory & retained legacy surfaces
| Project | Target frameworks | Notes |
| --- | --- | --- |
| `eShopLegacyMVC/eShopLegacyMVC.csproj` | `net10.0` | Primary ASP.NET Core MVC host. |
| `eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj` | `net10.0` | Production entry-point + integration tests that must run with real Azure/SQL services. |
| `eShopLegacyMVC.Test/eShopLegacyMVC.Test.csproj` | `net10.0` | MVC unit/controller suite. |
| `eShopLegacy.Common/eShopLegacy.Common.csproj` | `net10.0;net472` | Shared domain logic, retains net472 for rollback compatibility. |
| `eShopLegacy.Utilities/eShopLegacy.Utilities.csproj` | `net10.0;net472` | Shared helpers/utilities. |
| `eShopLegacy.Shared.Tests/eShopLegacy.Shared.Tests.csproj` | `net10.0;net472` (net472 conditional on Windows) | Serializer + SQL/deployment suites; Docker SQL prerequisites still missing. |
| `eShopLegacy.ProviderIntegrationTests/eShopLegacy.ProviderIntegrationTests.csproj` | `net10.0` (always) and `net472` on Windows | Real Service Bus + Blob + SQL cache regressions; currently all `NotExecuted`. |
| `eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj` | `net472`, `packages.config` | Approved rollback MVC5 host; built with VS MSBuild. |
| `tools/LegacyIdentityVerifier/LegacyIdentityVerifier.csproj` | `net472` | Windows-only rollback verifier; build succeeded, but real-service execution still pending future ops sign-off. |

## Config & pipeline verification
- `global.json` keeps SDK 10.0.405 + feature roll-forward pinned for all commands.
- `Directory.Build.props` / `Directory.Packages.props` centralize packages for the modern projects; legacy `packages.config` projects stay on their approved workflow.
- `.github/workflows/dotnet-ci.yml` runs a fast developer matrix and an unconditional Windows/Linux service-backed acceptance matrix. Secrets remain the bottleneck: when they are absent, the workflow now fails instead of bypassing coverage.
- `eng/pipelines/check-required-integrations.ps1` stays the authoritative enforcement script. Its Windows log above shows the exact missing tests; do not edit the script or delete tests to suppress those failures.

## Admission evidence & cleanup
- **Catalog database:** Ops still owns `CatalogSchemaDeploymentJob` and the additive SQL bundle ordering. Provide new receipts showing the job ran ahead of binaries for the commit you validate.
- **SQL cache / session:** Cache-table DDL belongs to the DBA/Ops owner; the application performs DML only. Session databases for tests must be disposable and recorded; none were provisioned here.
- **Identity schema:** No Identity schema owner approval, Data Protection ring, or certificate proof was captured. The final rerun must cite the shared ring location, certificate thumbprints/paths, and the approved owner.
- **Backups / PITR:** No backup chain or restore proof exists for this run. Produce backup IDs, restore timestamps/targets, integrity check outputs, and row/price/index comparisons before declaring readiness.
- **Cleanup manifests:** Since no resources were created, there is nothing to show. The next rerun must capture exact cleanup steps (queue completions, blob deletions, SQL database drops) for auditability.

## Known limitations / TODOs
- `eShopLegacyMVC.Legacy/Services/FileService.cs` retains the TODO “Switch to `CopyToAsync` when upgrading to .NET 8.” This is an intentional legacy limitation that remains until the rollback host is retired.
- Security advisories (`NU1902`, `NU1903`, `NU1904`) in both modern and legacy projects pre-date this run. They are tracked by earlier waves and were neither introduced nor resolved here.

## Evidence index
| Artifact | Path | SHA256 |
| --- | --- | --- |
| `dotnet --info` | `artifacts/final-verification/windows-20261218-02/dotnet-info.txt` | `96BE20B94F889FA2EC86D1630D7B762756B10ABB63DED22488106A0DA2FBAE3F` |
| `dotnet restore` log | `artifacts/final-verification/windows-20261218-02/dotnet-restore.txt` | `D19746DFAD64FAB4F890CE0E86221FFC5DB2EC30C07634BD955AF0DA8929E407` |
| `dotnet build` log | `artifacts/final-verification/windows-20261218-02/dotnet-build.txt` | `03CC11B2CA9CA78CD1D77908121830EFEF6C2ED6B90B92B3B7BED03D0183ED99` |
| `dotnet test` log | `artifacts/final-verification/windows-20261218-02/dotnet-test.txt` | `D1637FAF3F128A04791CAD7ED57C5F349B45F9C30D41C5A865E3A7ADCEB52A3E` |
| Integration script | `artifacts/final-verification/windows-20261218-02/integration-check.txt` | `BF4C1E63B4D4899C7C44A2A5246714E7E3C1430FAB0EC0F7D3C2EBFBDA5547D4` |
| `dotnet publish` log | `artifacts/final-verification/windows-20261218-02/dotnet-publish.txt` | `A6EE88256FC739CC36F823C0ACE7A7351089ED311ECD58104DA3873CBB83711A` |
| Publish output | `artifacts/final-verification/windows-20261218-02/publish/eShopLegacyMVC.dll` | `45DA02C706A19A9D3061C85F90906394402784577DF1252C28EAC9DE49CFA392` |
| Legacy NuGet restore | `artifacts/final-verification/windows-20261218-02/nuget-eshoplegacymvc-legacy.txt` | `2FF1611DB79CB1D0675D68122A2D137D48287075A3004902F2CF725A67A61F6D` |
| Legacy build log | `artifacts/final-verification/windows-20261218-02/msbuild-eshoplegacymvc-legacy-release.log` | `69BE48D54D9BB3A0F591911EC5D613D3616B9431088A96EF64420557F698EF9D` |
| Legacy package log | `artifacts/final-verification/windows-20261218-02/msbuild-eshoplegacymvc-legacy-package.log` | `43969FBED2E0B865067F1BC3568D3ABC4794B923D93BB88867134DD0FC277A05` |
| Legacy package | `artifacts/final-verification/windows-20261218-02/eShopLegacyMVC.Legacy.Release.zip` | `806EC70B6D13EA64D3F45FB4D2F47E57D4287A33FEF5E669CEFAC1AD1B9CC2A2` |
| LegacyIdentityVerifier build log | `artifacts/final-verification/windows-20261218-02/msbuild-legacyidentityverifier-release.log` | `B8972DD829F65FD0C24D3F30CABF65542C33ECA6E6EECEF143BD2AA14D86CFA0` |
| TRX archive | `artifacts/final-verification/windows-20261218-02/windows-20261218-02-trx.zip` | `E1756B516E557073094834C221425DB8F781CF74845CDFB1D293D3216AADC40F` |
| Log archive | `artifacts/final-verification/windows-20261218-02/windows-20261218-02-logs.zip` | `880C4126334A7E59BCF46D3A19405FAD0BC08142E6E978F5E61B508987CE5680` |

**Conclusion:** The Windows acceptance commands now have complete evidence—logs, TRX, hashes, publish outputs, and rollback artifacts—but every mandatory service-backed scenario, Linux parity run, seeding matrix, and admission receipt remains outstanding. Provide the required secrets/resources, rerun on both platforms with the prescribed host flows, capture real-service receipts and SQL/queue/Blob evidence, refresh schema/owner proofs, and update this file again before claiming final readiness.
