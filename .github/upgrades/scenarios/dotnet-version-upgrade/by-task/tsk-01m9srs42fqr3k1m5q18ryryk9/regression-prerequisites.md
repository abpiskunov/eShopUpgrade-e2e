## Provider and host regression prerequisites

These settings make the provider/host regressions reproducible on Windows and Linux without draining shared Azure resources. Missing settings now fail the suites immediately instead of skipping: configure the following before running.

| Purpose | Environment variables | Notes |
| --- | --- | --- |
| Shared resource lease | `ESHOP_TEST_RESOURCE_LEASE` | Required random, human-readable run id (for example, `eshop-ci-20240201-01`). Every Service Bus message body, blob name, SQL cache key and disposable database name includes this id so cleanup touches only owned resources. |
| Service Bus queue (provider + host) | `ESHOP_SERVICEBUS_CONNECTION_STRING`, `ESHOP_SERVICEBUS_QUEUE_NAME`, `ESHOP_SERVICEBUS_QUEUE_OWNER` | Create a dedicated Standard-or-better queue for automated tests. `ESHOP_SERVICEBUS_QUEUE_OWNER` must be a sanitized prefix (letters, numbers, `_` or `-`). Every `ESHOP_TEST_RESOURCE_LEASE` must begin with `<owner>-...`; mismatches fail immediately so shared queues cannot be spoofed. Tests use PeekLock, correlate by lease + payload, and abandon non-matching messages rather than draining the queue. |
| Provider blob containers | `ESHOP_BLOB_CONNECTION_STRING`, `ESHOP_BLOB_DOCUMENT_CONTAINER`, `ESHOP_BLOB_PICTURE_CONTAINER` | Containers must already exist and allow create/list/delete plus content-type updates. Provider suites upload blob names such as `integration-<lease>-<guid>.txt` and delete exactly those objects using bounded cancellation tokens. |
| Host blob environment | `ESHOP_BLOB_CONNECTION_STRING` | Host Azure blob tests spin up unique containers named `documents-hosttests-<guid>` / `pictures-hosttests-<guid>` inside the supplied storage account and delete them when the test disposes. No pre-provisioned containers are required. Missing credentials now fail the tests instead of returning Inconclusive. |
| SQL distributed cache | `ESHOP_SQLCACHE_CONNECTION_STRING`, `ESHOP_SQLCACHE_SCHEMA`, `ESHOP_SQLCACHE_TABLE` | The schema/table must exist (create it once per environment with the DDL below). Cache keys are prefixed with the lease id so runs do not collide. The login requires `SELECT/INSERT/DELETE/UPDATE` on that table. |
| SQL session + catalog databases | `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` | Points to an authorized SQL Server reachable from Windows and Linux agents. The login must have `CREATE DATABASE`, `ALTER`, and `DROP` permissions. Host tests create databases named `eshop_session_<lease>_<guid>` (sessions) and `eshop_catalog_<lease>_<guid>` (catalog) and drop them during disposal—there is no LocalDB fallback. |

### Queue ownership and message receipts

- `ESHOP_SERVICEBUS_QUEUE_OWNER` defines a sanitized queue-owner prefix (letters, numbers, `_`, `-`). Every `ESHOP_TEST_RESOURCE_LEASE` must start with `<owner>-`. The provider + host helpers validate this prefix contract and mark the run inconclusive if the lease does not prove ownership.
- Every Service Bus message body includes both the lease id and a per-test unique marker in at least one of the serialized fields (`Name`, `Description`, `PictureFileName`, or `PictureUri`). The receivers run in PeekLock mode, abandon non-matching messages, and complete only the message whose payload contains both markers plus the expected subject/content-type. No ReceiveAndDelete purge remains in the fixtures.
- When recording evidence, capture the sanitized receipt: queue name, message `Subject`, `ContentType`, `ApplicationProperties["catalogItemId"]`, and a redacted JSON body showing the correlated fields. Never log connection strings or entire payloads with customer data.
- `Catalog_Create_WithRealProviders_PublishesAndPersists` now writes `[ServiceBusReceipt]` lines into the MSTest output (captured in `artifacts/test-results/*.trx`), containing the queue name, lease id, subject, content-type, and catalog item id after each successful publish. Use these log entries as the authoritative receipt instead of re-reading the queue.
- Provider-only Service Bus regressions (`ServiceBusIntegrationTests`) record `[ProviderServiceBusPublish]`, `[ProviderServiceBusReceipt]`, `[ProviderServiceBusCleanup]`, and `[ProviderServiceBusReceive] ... timedOut=True` entries identifying the queue, lease, subject/content-type, catalog item id, message id, and completion outcome. These receipts live in the same TRX artifacts and prove which messages the test touched without draining unrelated queue traffic. `eng/pipelines/check-required-integrations.ps1` scans those TRX files and fails CI when any required queue/catalog/blob/session test is missing or did not pass.

### Resource provisioning

1. **Service Bus** – Provision a queue reserved for automation (for example, `eshop-tests`). Enable PeekLock receives and keep `MaxDeliveryCount` at defaults; no purge jobs should run because tests abandon non-matching traffic. Supply a Service Bus connection string (shared access policy or SAS) with Manage + Send + Listen permissions; the helpers construct `ServiceBusClient(connectionString)` and do not accept Azure AD token credentials.
2. **Blob storage** – Provider tests rely on pre-existing containers and clean up only blobs whose names contain the lease id. Host Azure blob tests create temporary containers and delete them; ensure the account permits container create/delete.
3. **SQL cache/session/catalog** – Use Azure SQL or on-prem SQL Server and grant the test login database-level DDL permissions. Run the distributed cache DDL ahead of time (same schema/table the app uses). The SQL login must tolerate rapid database create/drop operations initiated from CI.
4. **Catalog schema for real-host tests** – Each disposable catalog database created by the host suite must run `CatalogSchemaScripts.Deployment` (embedded in `eShopLegacy.Common`) before ASP.NET starts. The helper executed in tests performs this deployment immediately after `CREATE DATABASE`; no manual intervention is required once permissions are in place.

### Required SQL commands

- **Distributed cache table** – Execute once per environment (replace schema/table names as needed):

```sql
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'dbo')
BEGIN
    EXEC('CREATE SCHEMA [dbo] AUTHORIZATION [dbo]');
END;

IF OBJECT_ID(N'[dbo].[CacheData]', 'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[CacheData](
        [Id] NVARCHAR(449) NOT NULL PRIMARY KEY,
        [Value] VARBINARY(MAX) NOT NULL,
        [ExpiresAtTime] DATETIMEOFFSET NOT NULL,
        [SlidingExpirationInSeconds] BIGINT NULL,
        [AbsoluteExpiration] DATETIMEOFFSET NULL
    );
    CREATE NONCLUSTERED INDEX [IX_CacheData_ExpiresAtTime]
        ON [dbo].[CacheData]([ExpiresAtTime]);
END;
```

- **Catalog schema** – The host tests call `CatalogSchemaScripts.Deployment`, which executes `Catalog.Schema.sql`, the three hi-lo sequence scripts, and `Catalog.Preflight.sql` inside one transaction. Ensure the SQL login has permission to run that batch (including `CREATE TABLE`, `CREATE SEQUENCE`, `sp_getapplock`, and `INSERT/UPDATE/DELETE` on the catalog tables).

### Running the suites

```
# Cross-platform developer baseline (runs in CI fast job too)
dotnet build eShopLegacyMVC.sln --configuration Release
dotnet test eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj --configuration Release --no-build --framework net10.0 --filter "FullyQualifiedName~ProductionEntryPointTests|FullyQualifiedName~ProductionErrorPipelineTests"

# Full service-backed verification (Windows + Linux)
dotnet test eShopLegacyMVC.sln --configuration Release --no-build --framework net10.0 --logger trx --results-directory <path>
pwsh ./eng/pipelines/check-required-integrations.ps1 -ResultsDirectory <path>
```

The solution-wide command executes every modern test project and records TRX output under `<path>`. Immediately run `check-required-integrations.ps1`; it validates that the required catalog/queue/blob/session/provider tests all executed and passed. Publish the TRX folder, redact secrets from captured logs, and record the lease id, queue name and temporary database names so the owner can verify cleanup or investigate failures. When a platform lacks a required service, mark the job failed and note the missing prerequisite; falling back to mock providers is not permitted.

### Evidence capture

- Provider blob tests emit `[AzureBlobIntegrationTests] ...` creation lines along with `[Scenario] cleanup ...` or `[Scenario] cleanupFailed ...` entries for every blob they touched, so even failed deletes list the exact container/blob pair to remove manually. These appear inside the TRX output generated under `artifacts/test-results/`.
- Host infrastructure helpers write `[SqlServerTestDatabase] ...` (database create/drop attempts, server, lease, and any error message) plus `[AzureBlobStorageEnvironment] ...` (temporary container creation/deletion attempts and their outcomes) to the console, which MSTest records in the same TRX files.
- Provider Service Bus suites now log `[ProviderServiceBusPublish]`, `[ProviderServiceBusReceipt]`, `[ProviderServiceBusCleanup]`, and `[ProviderServiceBusReceive] abandoning.../timedOut=True` lines, while host catalog tests continue to emit `[ServiceBusReceipt]` and `[ServiceBusCleanup]` entries. Together these identify the exact queue, lease, subject, message id, catalog item id, and whether settlement succeeded.
- Because every create/delete/complete call now writes both the target identity and its success/failure into the MSTest output, you can reconstruct temporary queues, containers, blobs, and databases directly from the published TRX artifacts—even when a cleanup step throws or is interrupted—without guessing names from the lease alone.

### Catalog coverage expectations

- **Successful create** – `Catalog_Create_WithRealProviders_PublishesAndPersists` uses a real SQL catalog database plus the authorized Service Bus queue. It asserts that SQL contains the persisted row and Service Bus holds a message with matching subject, `catalogItemId`, and payload metadata before completing that single message.
- **Invalid payload** – `Catalog_Create_InvalidPayload_DoesNotPublishToServiceBus` posts a payload that fails model validation while still emitting a unique marker in the form body. The Service Bus receive helper confirms that no message containing that marker ever appears, ensuring we do not publish when the host returns the form with validation errors.
- **Publish failure after save** – `Catalog_Create_WhenPublishFailsAgainstRealServiceBus_ShowsErrorOnDetails` reconfigures the queue name to a non-existent, lease-prefixed queue. The host still saves to SQL, redirects to details, and shows the publish failure banner. The test verifies SQL persistence and HTTP surface area without mutating shared queues.

Document in the test evidence which of the three scenarios ran, along with the correlated SQL database names, catalog item ids, and sanitized Service Bus receipts.

### Cleanup expectations

- **Service Bus** – Tests call `Complete` only for the lease-correlated message they created and `Abandon` everything else. No queue-level drain occurs.
- **Blob storage** – Provider tests delete the specific blob names they wrote during the run (they track the exact GUID names). Host Azure blob tests drop the temporary containers they created. If cleanup fails, use the captured blob/container list from the test output to remove those exact objects; no automatic retry exists.
- **SQL** – Session and catalog tests drop the databases whose names include the lease id; cache tests remove only the specific cache keys they set.

### Wave 3 compatibility & cleanup inventory

- **SDK + build assets** – `global.json` pins .NET SDK `10.0.405`, Directory.Build.props now relies on NuGet.config for sources, and `dotnet build eShopLegacyMVC.sln` is the supported baseline on Windows and Linux.
- **Central package management** – Directory.Packages.props now owns EF Core, MSTest, Sqlite, Moq, Azure clients, etc., for the MVC app, MVC test conversions, shared tests, provider integration tests, host tests, and utilities. Legacy WAP projects remain outside CPM and keep their packages.config/binding redirects.
- **Target frameworks** – Shared.Tests and ProviderIntegrationTests default to `net10.0` everywhere and conditionally add `net472` only on Windows, so Linux `dotnet test` no longer attempts Framework-only runs. All retained net472 coverage exists solely for the Windows rollback host.
- **Service compatibility shims** – NullCatalogItemQueuePublisher remains opt-in, UseMockData / UseCustomizationData flags keep their behavior, and the SqlServer session + catalog helpers still require SQL DDL rights. No temporary publish/queue fallbacks remain.
- **CI + enforcement** – `.github/workflows/dotnet-ci.yml` runs the fast developer job plus the Windows/Linux acceptance matrix, injects the required Azure/SQL secrets, enforces serialized queue usage per OS, and executes `eng/pipelines/check-required-integrations.ps1` so any missing catalog/blob/session/provider coverage fails the workflow immediately.

### Emulator limitations

- Azure Service Bus does not have a production-grade on-premises emulator; the tests require a real namespace. Features such as PeekLock settlement, dead-letter routing and duplicate detection are unavailable in the old Service Bus Explorer emulator and cannot satisfy these checks.
- Azurite and the retired Azure Storage Emulator normalize file paths correctly but do not implement the production-grade features these regressions assert (SAS-governed container create/delete, persisted blob `ContentType`, and cross-region availability). Run the blob tests against a real storage account.
- SQL Server LocalDB is not supported: the session and catalog helpers require a full SQL Server instance that honors `CREATE/DROP DATABASE` from non-admin logins.

Record any provider outages (for example, queue/DB creation throttles) alongside the TRX artifacts so the CI owner can retry with real services. Integration evidence requires real Azure and SQL resources.***
