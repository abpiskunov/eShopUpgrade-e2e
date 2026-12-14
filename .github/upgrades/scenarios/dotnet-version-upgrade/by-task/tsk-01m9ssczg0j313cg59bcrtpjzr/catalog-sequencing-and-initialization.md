# Catalog EF Core sequencing, initialization and Blob ownership

## Deployment ownership and additive schema

- **Single deployment owner.** The Ops-run `CatalogSchemaDeploymentJob` (Wave 1 pipeline) is the only process allowed to execute `CatalogSchemaScripts.Deployment` while EF6 and EF Core share the database. Application startups and background jobs must only call the initializer; they never run schema SQL. The batch acquires an application lock (`CatalogSchemaDeployment`), runs inside a single transaction with `XACT_ABORT ON`, and fails fast when another deployment is in flight.
- **Additive-only batch.** `Catalog.Schema.sql` plus the three catalog hi/lo sequences are embedded under `eShopLegacy.Resources.Sql.*`. The batch executes each script with `EXEC(N'...')` and never issues `DROP`, `TRUNCATE`, `DELETE`, or `RESET`. Sequence definitions keep `INCREMENT BY 10` so legacy EF6 allocation blocks stay valid.
- **Preflight guard.** `Catalog.Preflight.sql` runs inside the same transaction. It checks that required tables, columns, foreign keys and decimal(18,2) price columns match the legacy metadata. If the schema diverged (for example, identity columns or wrong FK cascade modes) the batch throws before touching data.
- **Separation from startup.** `CatalogInitializationService` never calls the deployment batch. Hosts must run the deployment SQL (the literal string exposed by `[eShopLegacy.Catalog.Seeding.CatalogSchemaScripts]::Deployment`) under controlled change windows after taking backups of the catalog schema. A typical invocation is `powershell -Command "& {Add-Type -Path .\eShopLegacy.Common\bin\Release\net10.0\eShopLegacy.Common.dll; $sql=[eShopLegacy.Catalog.Seeding.CatalogSchemaScripts]::Deployment; sqlcmd -S <server> -d <database> -b -Q $sql}"`.
- **Rollback expectations.** Because the batch is fully transactional, failure before `COMMIT` automatically rolls back changes. When the preflight detects incompatible populated schemas, stop the rollout and coordinate with the deployment owner to remediate the schema; do **not** restore or drop catalog data unless the owner explicitly decides to roll back the whole change window from backup.

## Initialization, seeds and blob sinks

- **UseMockData.** When true, startup bypasses `CatalogInitializationService` entirely (no SQL, no picture changes) and the legacy MVC seed path keeps test data via the mock initializer. Leave this enabled on developers’ machines that do not provision SQL/Blob prerequisites.
- **UseCustomizationData.** When true, the initializer requires four host-provided files (Brands.csv, Types.csv, Items.csv, CatalogItems.zip) via an `ICatalogSeedFileProvider`. Missing CSVs fall back to the embedded defaults exactly once per file; invalid CSV content or lookup mismatches throw. The ZIP is mandatory—if it is missing, initialization fails cleanly before any row commits.
- **Transactional flow.** Initialization opens an explicit serializable transaction, holds the catalog schema lock (`sp_getapplock 'CatalogInitialization'`) and inserts principals before dependent rows so FKs match legacy IDs. After database rows finish, the picture sink uploads custom assets. Blob uploads occur outside SQL Server’s transaction scope, so files uploaded before a failure remain in storage; reruns overwrite the same names but never delete unrelated blobs automatically.
- **Blob contract.** `BlobCatalogPictureSink` uses `IPictureStorage` to upload each archive entry by name after validating for traversal attempts. It never clears containers or enumerates unrelated objects, so existing content remains untouched. Re-running initialization only overwrites the file names present in the archive.
- **Failure recovery.** The initializer surfaces precise exceptions (missing archive, lookup mismatch, upload failure). Operators should re-stage the inputs or fix the storage issue, then re-run initialization; the transaction guarantees a clean retry.

## Fresh start and populated-database guidance

1. **Preflight/backup.** Before the first EF Core deployment in an environment, back up the catalog schema (tables + sequences) and run `CatalogSchemaScripts.Preflight` against the target database. Any deviation from the EF6 metadata must be resolved before continuing.
2. **Additive deployment.** Run the deployment batch exactly once per environment (or anytime schema resources must be added). Only the designated deployment owner executes it.
3. **Initialization order.** With schema in place, run `CatalogInitializationService.InitializeAsync` (or the equivalent hosted job) with `UseMockData=false`. Pass `UseCustomizationData=true` only after staging CSV/ZIP payloads and the Blob picture sink dependency.
4. **Concurrent fresh starts.** The initializer’s application lock and serializable transaction prevent multiple hosts from inserting rows simultaneously. Allow only one host to run initialization at a time; other hosts should wait for completion.
5. **Fallbacks.** Missing CSVs revert to embedded defaults; invalid CSV content or lookup mismatches throw and leave the database empty so operators can fix the inputs. Blob uploads are skipped when customization data is disabled, and custom uploads never delete existing pictures outside their own filenames.
6. **Recovery.** On failure, rerun initialization after fixing the underlying issue (CSV fix, Blob availability, etc.). Because the database transaction rolls back and Blob uploads are staged before commit, reruns do not duplicate rows or reset the hi/lo allocation, although any blobs uploaded before the failure remain until the next run overwrites them.

## Commands and verification

- **Schema deployment (SQLCMD example):**
  ```powershell
  Add-Type -Path .\eShopLegacy.Common\bin\Release\net10.0\eShopLegacy.Common.dll
  $deployment = [eShopLegacy.Catalog.Seeding.CatalogSchemaScripts]::Deployment
  sqlcmd -S <server> -d <database> -b -Q $deployment
  ```
  Replace `<server>` / `<database>` with the shared catalog database. Ensure the login has rights to create tables, sequences and application locks.
- **Initialization smoke tests (shared library suites):**
  ```powershell
  dotnet test eShopLegacy.Shared.Tests/eShopLegacy.Shared.Tests.csproj -f net10.0 --filter Catalog
  # Placeholder: net472 CatalogIntegration cases remain skipped until real SQL/Blob services are wired.
  ```
  The current net10.0 target runs against EF Core’s in-memory provider to exercise sequence allocation, concurrency/idempotency, CSV validation, and Blob failure recovery without SQL dependencies. EF6 (`net472`) integration tests that require real SQL Server/Blob infrastructure are deferred; Wave 2 owns re-enabling those suites when the shared services are available.
- **Blob verification.** After a customization initialization run, use `Get-AzStorageBlob` (or the storage provider’s CLI) to confirm that only the files present in the ZIP changed and that unrelated objects remain untouched.

## Secrets, prerequisites and handoff

- **SQL Server.** Requires a reachable SQL Server 2022+ instance or container with `sa` access for deployments/tests. Set `CatalogInitializationOptions.CommandTimeout` high enough for cold-start environments.
- **Blob storage.** Provide an `IPictureStorage` implementation wired to Azure Blob Storage (configured via appsettings secrets). The initializer writes only to the configured container and never deletes existing data; operations must clean up stray uploads manually if a failure occurs mid-run.
- **Cache tables.** The distributed cache schema/table remains under the legacy host’s ownership. Catalog schema deployments do not touch cache tables; coordinate separately if that responsibility ever moves.
- **Wave 2 handoff.** Shared APIs—`CatalogInitializationService`, `CatalogSeedOptions`, `ICatalogPictureSink`, `CatalogSequenceInstaller`—now live in `eShopLegacy.Common`. Today’s validation covers the net10 in-memory sequencing surface only; Wave 2 inherits the real SQL Server/Blob verification (including the deferred EF6 integration runs) and the eventual removal of the EF6 host.

These notes tie the deployment batch, initialization pipeline, and Blob requirements to concrete commands so operations can execute additive, non-destructive deployments while EF6 and EF Core share the database.
