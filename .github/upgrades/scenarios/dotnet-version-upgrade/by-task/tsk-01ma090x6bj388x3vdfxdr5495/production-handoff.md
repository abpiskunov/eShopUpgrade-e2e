# eShopLegacyMVC Core Host – production handoff

This document composes the previously delivered catalog, storage, session and authentication modules into the production ASP.NET Core host. It records the shared-writer inventory, additive-only SQL workflow, configuration/secret expectations across Windows and Linux, and the verification/cutover steps that preserve the System.Web rollback host.

## Data writers and schema owners

| Concern | Writer | Physical owner | Notes |
| --- | --- | --- | --- |
| Catalog tables (`CatalogItem`, `CatalogBrand`, `CatalogType`, `PersistedGrant`, picture metadata) | Core host via EF Core `CatalogDbContext`; legacy host remains read-only after cutover | **CatalogSchemaDeploymentJob** (Ops-run stored procedure bundle). This job is the only source of DDL. Core host issues DML only. | All catalog changes are additive. Sequence/hi-lo settings stay in SQL objects managed by the job; EF Core receives the current values via `CatalogSequenceValueSource`. |
| Distributed session cache (`CacheData` schema/table) | Core host write/read for `SessionStateManager`. Legacy host keeps the existing SQL cache for rollback. | **SessionCacheOperations** (DBA team). Provision via `SqlCache` scripts with restricted DDL credentials; runtime identity only executes CRUD on `CacheData`. | Required columns: `Id`, `Value`, `ExpiresAtTime`, `SlidingExpirationInSeconds`, `AbsoluteExpiration`. Metadata columns `MachineName`, `SessionStartTime`, `DemoItem` remain enforced through middleware. |
| ASP.NET Identity tables | Legacy MVC host retains ownership for rollback, Core host reads/writes via EF Core `LegacyIdentityDbContext`. | **IdentitySchemaOps** team. Schema is frozen; no EF migrations generated. | Authentication hashing compatibility evidence is tracked in `identity-authentication.md`. |
| Blob containers (`eshop-documents`, `eshop-pictures`) | Core host and storage background jobs | **StorageOps** (Wave 1 handoff). Containers are provisioned once; overwrite rules (same basename replaces prior version, metadata entries record `LastModifiedUtc`). |

### Additive deployment checklist

1. Ops executes CatalogSchemaDeploymentJob in the deployment window to add any required columns/indexes. No EF `Migrate` or `EnsureCreated` runs anywhere (both hosts explicitly disable initializers).
2. DBA team applies session-cache DDL using the shared script, then grants the runtime principal `EXEC` on `sp_getapplock` and CRUD on `dbo.CacheData`. Identity schema is untouched.
3. Before promoting Core host, capture full database backups plus PITR verification per Ops-run book.
4. After catalog queues drain and storage verifies, retain backups until rollback window expires; rollbacks never drop catalog columns or revert identity data, they switch traffic back to the System.Web host.

## Configuration and secret requirements

| Setting | Source | Description |
| --- | --- | --- |
| `Catalog:Queue:*` | Azure Service Bus shared access policies | Use the verified Wave 1 queue subject/body contracts. The Core host no longer overrides the subject automatically—set it explicitly when a per-environment value is required. |
| `Storage:Documents|Pictures` | Azure Storage connection strings stored in Key Vault | Each environment uses unique containers. During cutover, copy any new pictures/documents from Core back to the rollback host namespace using the documented blob sync script. |
| `Session:Cache:ConnectionString` | SQL connection string kept in Key Vault | Required on all hosts/tests. The connection must point to the dedicated SQL cache database—not a shared production cache. For test hosts, set `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING`; otherwise the Host.Tests fixture falls back to SqlLocalDB (Windows only). |
| `DataProtection:KeyDirectory` | Cross-platform durable mount | Production/staging require an absolute path (UNC such as `\\fileserver01\eshop\keys` or a mounted `/mnt/eshop-keys`). Development falls back to `App_Data/DataProtection-Keys`. |
| `DataProtection:KeyEncryption` | PFX or certificate thumbprint stored alongside secrets | Provide either `CertificatePath`+`CertificatePassword` (for Linux containers) or `CertificateThumbprint`/store metadata (for Windows). Program.cs now fails startup outside Development when encryption is missing. |
| `UseMockData` & `UseCustomizationData` | Existing configuration | Documented behavior remains: production uses `UseMockData=false`, `UseCustomizationData=true`. Host.Tests override to `true/false` respectively to avoid long-running initialization. |

### Environment key maps

- **Windows**: mount the durable key ring as `X:` and point `DataProtection:KeyDirectory` to `X:\eshop-dp`. Certificates live in the LocalMachine\My store.
- **Linux**: mount the same SMB share via CIFS to `/mnt/eshop-dp` and set `DataProtection__KeyDirectory=/mnt/eshop-dp`. Provide a `.pfx` path under `/mnt/secrets/eshop-dp/eshop-dataprotection.pfx`.
- **Containers**: pass both values through Kubernetes secrets or Azure App Configuration references; never bake them into container images.

## Cutover, rollback and storage synchronization

1. **Preflight** – verify backups, run additive catalog/session scripts, confirm Service Bus, Blob Storage, SQL cache and Azure AD client registrations.
2. **Traffic ramp** – route a small percentage of traffic to the Core host via the front-door rule group while monitoring queue depth and SQL session growth.
3. **Blob/file sync** – use the documented Wave 1 sync script to copy new documents/pictures written during the ramp to the legacy containers so rollback stays lossless. Track collisions: Core pictures always overwrite by basename, so collision logs must be reviewed before rollback.
4. **Full cutover** – once telemetry (Application Insights request success, queue publishing, SQL CRUD rates) stays steady for 30 minutes, route 100% of traffic.
5. **Rollback** – reverse the routing only. Do **not** drop SQL schema changes or delete blobs. Copy Core-written blobs back to the rollback namespace before finalizing.

## Verification matrix

### Host.Tests prerequisites

| Test resource | How to satisfy it |
| --- | --- |
| SQL session cache | Set `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` to a disposable SQL Server before running `dotnet test`. The tests create/drop a unique `eshop_session_*` database. On Windows the fallback LocalDB instance `eShopSession` is used; start it with `sqllocaldb s eShopSession` if needed. |
| Blob storage | The in-memory blob server is automatic; no external dependency. |

### Required commands

Run these on both Windows and Linux (after configuring the prerequisites above):

```
dotnet build eShopLegacyMVC.sln
dotnet test eShopLegacyMVC.sln --logger "trx;LogFileName=TestResults.trx" --results-directory ./artifacts/testresults
```

Publish validation (used for release artifacts):

```
dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -r win-x64 --self-contained false
dotnet publish eShopLegacyMVC/eShopLegacyMVC.csproj -c Release -r linux-x64 --self-contained false
```

Document actual outputs (bin/publish folders) alongside Service Bus/SQL/Blob connection settings for reproducibility. Never claim success until the commands complete with a configured SQL cache and Service Bus connection.

### Service verification checklist

- Catalog CRUD across pagination, validation errors, and save-before-publish queue emission (see `CatalogIntegrationTests`).
- `/api/files` and `/api/v1/files` brand exports including the `X-eShopLegacy-BrandExport-Version: v1` header.
- Document upload/list/download/overwrite through Blob Storage with MIME preservation.
- Picture upload from Catalog, default/migrated/custom picture rendering.
- SQL session metadata persistence across host restarts (`MachineName`, `SessionStartTime`, `DemoItem`).
- Authentication + antiforgery flows validated by `AuthenticationFlowTests`.

### Evidence & pending items

- **Provided**: auth hash compatibility (`identity-authentication.md`), catalog sequencing (`catalog-sequencing-and-initialization.md`), blob/file contract (`blob-storage-migration.md`), brand export contract (`brand-export-contract.md`), rollback package inspection logs (Wave 1/2 outputs), Host.Tests logs (current run requires SQL connection).
- **Pending proof**: rerun Host.Tests and full solution tests with `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` populated on both Windows and Linux; capture TRX artifacts plus catalog CRUD/queue/document verification scripts referencing real services. Record populated/fresh/repeated/overlap SQL seeds and auth-hash evidence for this run before handoff to Wave 3.

## Data Protection expectations

- `DataProtection:KeyDirectory` must point to the shared durable mount described above. Deployment pipelines fail the health check if the value is missing or relative in non-development environments.
- Provide either:
  - `DataProtection:KeyEncryption:CertificatePath` plus secret-managed password (recommended for Linux/container hosts), or
  - `DataProtection:KeyEncryption:CertificateThumbprint` with `StoreLocation`/`StoreName` for Windows hosts.
- Certificates follow the standard Azure Key Vault issuance pipeline and rotate on the same cadence as the Service Bus shared access keys. Update the configuration and recycle the host after rotation; keys remain readable because Data Protection records the certificate id with each XML element.

## Legacy host retention

The System.Web rollback host, Windows-only build and MSBuild packaging remain in `eShopLegacyMVC.Legacy`. Rebuild it with:

```
msbuild /restore /p:Configuration=Release /p:RestorePackagesConfig=true eShopLegacyMVC.Legacy/eShopLegacyMVC.Legacy.csproj
msbuild eShopLegacyMVC.Legacy/eShopLegacyMVC.Legacy.csproj /p:Configuration=Release /p:DeployOnBuild=true /p:PackageLocation=artifacts/rollback-package.zip
```

Do not delete the project, tests or packaging outputs. Traffic cutover is controlled by the front-door rule group and can be reversed within minutes as long as the rollback ZIP is current.
