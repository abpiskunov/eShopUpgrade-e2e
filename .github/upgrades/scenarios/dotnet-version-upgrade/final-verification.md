# Final verification status — 18 Dec 2026

## Scope, revision, SDK
- **Repository/branch:** `rep_01M9S8PHQ4KQVX92JFA3TW5RFD` (`abpiskunov/eShopUpgrade-e2e`), branch `studio/3yja5x9a/skf2vpww-3`, diff target `origin/main`.
- **Commit under test:** `68837b9` (HEAD at time of run).
- **Target framework:** .NET 10 (LTS) per work-item scenario.
- **Pinned SDK:** `.github/upgrades/scenarios/dotnet-version-upgrade` documents inherit `global.json` (10.0.405, `latestFeature` roll-forward).
- **dotnet --info (Windows):** Microsoft .NET SDK 10.0.405 on Windows Server 2022 Datacenter (win-x64), CLI RID `win-x64`. Output archived with run artifacts.
- **Run IDs:** `eshop-final-win-20261218-01` (Windows). No Linux run completed—runner access blocked.

## Platform & scenario matrix
| Platform | `dotnet restore/build/test eShopLegacyMVC.sln` | `check-required-integrations.ps1` | Required host flows (catalog CRUD + queue, document/picture flows, `/api/files` brand export replay, SQL session/cache persistence, seeding matrix, consumer replay) | Status |
| --- | --- | --- | --- | --- |
| Windows | ✅ Commands completed with warnings (package advisories). Tests succeeded but service-backed suites were **Skipped** because Azure Service Bus, Blob Storage, SQL session/cache secrets were unavailable. Evidence: TRX + logs below. | ❌ Script failed: `Required test CatalogScenarioTests.CreateCatalogItemAsync did not execute (NotExecuted)` plus eight other required tests. Cause: missing secrets prevented discovery from running service-backed fixtures. | 🚫 Not run. `host-verification.md`, `production-handoff.md`, `regression-prerequisites.md`, `legacy-test-mapping.md`, `brand-export-contract.md`, and `blob-storage-migration.md` steps all require real Azure/SQL identities that were not provisioned for this session. | Windows readiness is **blocked** pending real-service reruns. |
| Linux | 🚫 Not run. No authorized Linux .NET 10 runner or secret bundle was available in this environment. | 🚫 Not run. | 🚫 Not run. | Linux readiness is **unverified**. |

## Windows evidence (`eshop-final-win-20261218-01`)
### Commands & exit codes
1. `dotnet --info` → exit 0. Saved raw output.
2. `dotnet restore eShopLegacyMVC.sln` → exit 0; warnings only (`NU1902/NU1701` about Newtonsoft.Json 13.0.1, AngleSharp 0.17.1, SQLitePCLRaw.bundle_green 2.1.5, System.IdentityModel.Tokens.Jwt 5.2.2).
3. `dotnet build eShopLegacyMVC.sln` → exit 0; same warning set.
4. `dotnet test eShopLegacyMVC.sln --logger trx --results-directory artifacts/final-verification/windows-20261218/trx` → exit 0. All modern projects executed; required integration suites that hit Azure resources were discovered but Skipped (NotExecuted) because the environment variables mandated in `production-handoff.md` were not present.
5. `pwsh ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory artifacts/final-verification/windows-20261218/trx` → exit 1. Script lists the nine required tests (catalog CRUD with Service Bus/Blob, SQL session, consumer flows) that did not execute.
6. `.tools/nuget.exe restore eShopLegacyMVC.Legacy.sln -SolutionDirectory .` → exit 0 (pre-req for legacy build).
7. `msbuild eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false` → exit 0 (13 retained framework warnings). Log stored under artifacts.
8. `dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o artifacts/final-verification/windows-20261218/publish` → exit 0; published binaries hashed below.

### TRX artifacts (Windows)
| Assembly / scenario | Path | SHA256 |
| --- | --- | --- |
| eShopLegacyMVC.Host.Tests (net10.0) | `artifacts/final-verification/windows-20261218/trx/_a1e7a099b2aa7f2554b8255b05109daebtr_1_1.trx` | `1ED9E2B0BF93E478D3E20F6557A3E9C538374EF70DD13A2A34CAB761F22FCAA5` |
| eShopLegacyMVC.Host.Tests (net10.0) | `.../_a1e7a099b2aa7f2554b8255b05109daebtr_1_2.trx` | `911375E92D1C89A4F475B8B317822E66A7385F0BC5C79FFB49D0A3F56DACB631` |
| eShopLegacy.ProviderIntegrationTests (net472) | `.../_5051f84de41a7b7f225faabff7553f4betq_1_1.trx` | `36168DF6C2B2719E4EBB5C87B90DD117BE75EFBF1A5AB7754BF986BFC13CF551` |
| eShopLegacy.ProviderIntegrationTests (net472) | `.../_5051f84de41a7b7f225faabff7553f4betq_1_2.trx` | `4C9C1432258588EA814421C61D5430CA22118EF17FEFC8E61FC3F3B547E2889D` |
| eShopLegacyMVC.Test (legacy Web API dependencies) | `.../_1ba0ab0909bc42a77cc13de93295a7d3trx_1_1.trx` | `442DD211E7691FADCC38F3FDE53C52D1B5CC7D6D47C5B5BA6B9D98053C03586E` |
| eShopLegacyMVC.Host.Tests (net10.0 EntryPoint/Prod pipeline) | `.../_c4411b8125cc1d6899fca47f93029a8adrx_1_1.trx` | `DD5E716649D35CA03AB3B7200B542B992B1D7C5C9BCF8E27DA64C03DA477DDFC` |

### Additional artifacts
| Artifact | Path | SHA256 / Notes |
| --- | --- | --- |
| Legacy rollback build log | `artifacts/final-verification/windows-20261218/msbuild-eshoplegacymvc-legacy-release.log` | `B7A5E26C3B56D57DB774F79DF2055C9598085EB4EFC629AFBA0477501414F55B` |
| Published ASP.NET Core host | `artifacts/final-verification/windows-20261218/publish/eShopLegacyMVC.dll` | `6A956B2C50D015CD6D819C5C86C5B62025B90FDD9C84145595568E5874F5167D` |

### Observed warnings
- `NU1902` (`Newtonsoft.Json` 13.0.1) and `NU1701` (`AngleSharp`, `SQLitePCLRaw.bundle_green`, `System.IdentityModel.Tokens.Jwt`) flagged by `dotnet restore/build/test`. These advisories pre-date this run and are tracked in prior waves; no new packages were introduced.
- Legacy MSBuild warnings: expected `MSB3277/MSB3245` binding suggestions from retained net472 rollback dependencies (`System.ValueTuple 4.0.5.0`, `System.Web` infrastructure). No new failures surfaced.
- Integration script failure documents unexecuted tests rather than infrastructure errors; see rerun checklist.

## Outstanding verification gaps
1. **Linux parity:** No authorized Linux .NET 10 runner or service secrets were supplied, so none of the required commands or flows executed on Linux.
2. **Service-backed host verification (`host-verification.md`):** Catalog create/edit/delete (valid & invalid), queue inspection, failure-injection save, and lack of resend UI were not proven.
3. **Blob/document scenarios (`blob-storage-migration.md`):** Document list/upload/download, same-basename overwrite, MIME/cache headers, `/items/{id}/pic` fallback tests not run.
4. **Brand export contract (`brand-export-contract.md`):** `/api/files` + `/api/v1/files` responses were not captured from a live host nor replayed through the consumer fixture.
5. **SQL session/cache persistence (`regression-prerequisites.md`):** DemoItem persistence across process restarts, cache expiry behavior, multi-instance discrimination, and explicit cache-failure handling remain unverified.
6. **Seeding matrix:** Fresh vs populated SQL databases with `UseMockData/UseCustomizationData` permutations, concurrent hosts, idempotence, and hi/lo allocation evidence was not produced.
7. **Consumer replay + queue validation:** No Service Bus queue owner lease was created, and no captured JSON/payload replay evidence exists for this run.
8. **Database admission receipts (`task.md`/`production-handoff.md`):** Ops-run catalog DDL ownership, cache schema owner grants, and PITR/backup evidence were not refreshed for this revision.

Until these gaps are closed on both Windows and Linux with real resources, readiness cannot be claimed.

## Required rerun inputs
### Environment prerequisites
Provision disposable, authorized resources and inject these secrets/environment variables for each run (unique per OS, owner-prefixed leases as required):
- `ESHOP_SERVICEBUS_CONNECTION_STRING`, `ESHOP_SERVICEBUS_QUEUE_NAME`, `ESHOP_SERVICEBUS_QUEUE_OWNER`
- `ESHOP_BLOB_CONNECTION_STRING`, `ESHOP_BLOB_DOCUMENT_CONTAINER`, `ESHOP_BLOB_PICTURE_CONTAINER`
- `ESHOP_SQLCACHE_CONNECTION_STRING`, `ESHOP_SQLCACHE_SCHEMA`, `ESHOP_SQLCACHE_TABLE`
- `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` (distinct database per run; Windows LocalDB fallback is not acceptable on shared hosts)
- `ESHOP_TEST_RESOURCE_LEASE`
- Approved SQL catalog database plus credentials for EF Core runtime and deployment
- Identity schema owner credentials or Windows fixture (per `legacy-test-mapping.md`)

### Commands per platform
Run all commands on Windows **and** Linux runners at the same commit:
```text
dotnet --info
dotnet restore eShopLegacyMVC.sln
dotnet build eShopLegacyMVC.sln
dotnet test eShopLegacyMVC.sln --logger trx --results-directory <abs-path>
pwsh ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory <same-abs-path>
```
Capture sanitized console output, TRX files, exit codes, and the script transcript. Immediately follow with:
```text
.tools/nuget.exe restore eShopLegacyMVC.Legacy.sln -SolutionDirectory .
msbuild eShopLegacyMVC.Legacy.sln /restore /t:Build /p:Configuration=Release /p:RestorePackagesConfig=true /nodeReuse:false
msbuild eShopLegacyMVC.Legacy/eShopLegacyMVC.csproj /t:Package /p:Configuration=Release /p:PackageLocation=<abs-rollback-zip> /nodeReuse:false
dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -o <abs-publish-dir>
```

### Host flows to execute (both OSes)
Follow `host-verification.md` exactly:
1. Deploy the published site with production-like HTTPS certs and shared Data Protection keys.
2. Exercise catalog create/edit/delete (valid + invalid inputs), including save-before-publish ordering and induced Service Bus failures; verify queue messages (subject, JSON body, catalogItemId) and Blob assets.
3. Run document list/upload/download/overwrite tests, confirm MIME/cache headers, SHA256, `/api/files` + `/api/v1/files` JSON (PascalCase Id/Brand) including empty/non-ASCII fixtures, and replay captured responses through the approved consumer comparison fixture.
4. Test `/items/{id}/pic` default/migrated/custom ZIP pictures and explicit 404 paths.
5. Validate SQL session/cache persistence: DemoItem state across requests, expiry, restart, multi-instance concurrency, and intentional cache failures without memory fallback.
6. Execute seeding matrix scenarios (fresh vs populated DB, UseMockData true/false, UseCustomizationData true/false, concurrent hosts, repeated runs) and record SQL receipts for each named requirement (`Deployment_preserves_populated_catalog_data`, etc.).
7. Record sanitized host logs, HTTP traces, SQL/Blob/queue identifiers, and cleanup manifest; include hashes and durable storage locations in this document when rerun.

## Project inventory & retained legacy surfaces
| Project | Target frameworks | Notes |
| --- | --- | --- |
| `eShopLegacyMVC/eShopLegacyMVC.csproj` | `net10.0` | Main ASP.NET Core host. |
| `eShopLegacyMVC.Host.Tests` | `net10.0` | Production entry-point and pipeline tests. |
| `eShopLegacyMVC.Test` | `net10.0` (modern), legacy harness uses restored System.Web bits | Exerts legacy controller logic without service dependencies. |
| `eShopLegacy.Common`, `eShopLegacy.Utilities` | `net10.0;net472` | Shared libraries bridging modern host and rollback. |
| `eShopLegacy.Shared.Tests` | `net10.0;net472` | Serializer + helper coverage, uses `Microsoft.NETFramework.ReferenceAssemblies`. |
| `eShopLegacy.ProviderIntegrationTests` | `net10.0;net472` | Azure provider integration fixture (requires secrets). |
| `eShopLegacyMVC.Legacy`, `eShopLegacyMVC.Legacy.Test`, `eShopLegacyMVC.Legacy.Identity`, etc. | `net472`, `packages.config` | Approved rollback surface; built via VS MSBuild only. |
| `tools/LegacyIdentityVerifier/LegacyIdentityVerifier.csproj` | `net472` | Keeps Windows Identity fallback per rollback decision. |

Approved rollback components remain in-place; do not remove until legacy path is explicitly retired.

## Config & pipeline verification
- `global.json` pins SDK 10.0.405 with `latestFeature` roll-forward (prevents mixing preview SDKs).
- `Directory.Build.props`/`Directory.Packages.props` centralize package versions for modern projects while excluding legacy `packages.config` projects, matching `brand-export-contract.md` decisions.
- `.github/workflows/dotnet-ci.yml` already runs the same solution-level restore/build/test matrix on Windows and Linux GitHub-hosted runners when secrets are provided, enforcing the acceptance commands post-upgrade.
- `eng/pipelines/check-required-integrations.ps1` remains the authoritative enforcement script; its failure in this run is expected without Service Bus/Blob/SQL secrets and must pass before claiming readiness.

## Known limitations / TODOs
- `eShopLegacyMVC.Legacy/Services/FileService.cs` still contains the TODO “Switch to `CopyToAsync` when upgrading to .NET 8” because the rollback host must continue using synchronous copy on .NET Framework. This is an acknowledged legacy limitation, not a regression.
- Security advisories (`NU1902`, `NU1903`) reference packages that Wave 3 already triaged. No changes were made here; the warnings persist until the owning wave updates or replaces those dependencies.
- No new TODOs or STUB markers were introduced in this run.

## Evidence index
| Artifact | Location (relative to repo root) | Hash / notes |
| --- | --- | --- |
| Windows TRX directory | `artifacts/final-verification/windows-20261218/trx/` | Individual file hashes listed above. |
| Legacy MSBuild log | `artifacts/final-verification/windows-20261218/msbuild-eshoplegacymvc-legacy-release.log` | SHA256 `B7A5E26C3B56D57DB774F79DF2055C9598085EB4EFC629AFBA0477501414F55B`. |
| Published ASP.NET Core binaries | `artifacts/final-verification/windows-20261218/publish/` | Example hash: `eShopLegacyMVC.dll` SHA256 `6A956B2C50D015CD6D819C5C86C5B62025B90FDD9C84145595568E5874F5167D`. |
| `dotnet --info` output | `artifacts/final-verification/windows-20261218/dotnet-info.txt` | SHA256 `3DCDBA7CF3AB4D81B29AE37927842AC6F11A2202B0061CEFB5A24550AB99E694`. |
| Integration script failure log | `artifacts/final-verification/windows-20261218/check-required-integrations.txt` | SHA256 `CFD025C82CBD578050EB986E28C06AABE2CF04ACF2F858FCA2113ADDE46AC682`; lists the nine NotExecuted tests. |

## Admission evidence outstanding
- Ops-run `CatalogSchemaDeploymentJob` receipts, SQL-first additive bundle approvals, cache schema owner grants, and Identity schema owner proof were **not refreshed** for this revision. Update `task.md` references with current approvals before claiming deployment readiness.
- Documented cleanup manifests for SQL databases, Blob containers, and Service Bus queues remain outstanding because no real resources were allocated in this run. Future reruns must record creation + teardown evidence for every disposable asset.

**Conclusion:** Windows-only build/test evidence exists but does not satisfy final validation because Linux parity and every service-backed verification flow remain unexecuted. Provide the required credentials/resources, rerun the full matrix on both platforms, and update this document with sanitized durable evidence before asserting readiness.
