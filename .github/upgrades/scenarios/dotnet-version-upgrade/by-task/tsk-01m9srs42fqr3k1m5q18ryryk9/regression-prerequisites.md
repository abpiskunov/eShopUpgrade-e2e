## Provider and host regression prerequisites

These settings make the provider/host regressions reproducible on Windows and Linux without draining shared Azure resources. Missing settings now fail the suites immediately instead of skipping: configure the following before running.

| Purpose | Environment variables | Notes |
| --- | --- | --- |
| Shared resource lease | `ESHOP_TEST_RESOURCE_LEASE` | Required random, human-readable run id (for example, `eshop-ci-20240201-01`). Every Service Bus message body, blob name, SQL cache key and disposable database name includes this id so cleanup touches only owned resources. |
| Service Bus queue (provider + host) | `ESHOP_SERVICEBUS_CONNECTION_STRING`, `ESHOP_SERVICEBUS_QUEUE_NAME`, `ESHOP_SERVICEBUS_QUEUE_OWNER` | Create a dedicated Standard-or-better queue for automated tests. Set `ESHOP_SERVICEBUS_QUEUE_OWNER` to the same lease id to attest ownership; mismatches block the run. Tests use PeekLock, correlate by lease + payload, and abandon non-matching messages rather than draining the queue. |
| Provider blob containers | `ESHOP_BLOB_CONNECTION_STRING`, `ESHOP_BLOB_DOCUMENT_CONTAINER`, `ESHOP_BLOB_PICTURE_CONTAINER` | Containers must already exist and allow create/list/delete plus content-type updates. Provider suites upload blob names such as `integration-<lease>-<guid>.txt` and delete exactly those objects using bounded cancellation tokens. |
| Host blob environment | `ESHOP_BLOB_CONNECTION_STRING` | Host Azure blob tests spin up unique containers named `documents-hosttests-<guid>` / `pictures-hosttests-<guid>` inside the supplied storage account and delete them when the test disposes. No pre-provisioned containers are required. Missing credentials now fail the tests instead of returning Inconclusive. |
| SQL distributed cache | `ESHOP_SQLCACHE_CONNECTION_STRING`, `ESHOP_SQLCACHE_SCHEMA`, `ESHOP_SQLCACHE_TABLE` | The schema/table must exist (create it once per environment with the published DDL). Cache keys are prefixed with the lease id so runs do not collide. The login requires `SELECT/INSERT/DELETE/UPDATE` on that table. |
| SQL session + catalog databases | `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` | Points to an authorized SQL Server reachable from Windows and Linux agents. The login must have `CREATE DATABASE`, `ALTER`, and `DROP` permissions. Host tests create databases named `eshop_session_<lease>_<guid>` (sessions) and `eshop_catalog_<lease>_<guid>` (catalog) and drop them during disposal—there is no LocalDB fallback. |

### Resource provisioning

1. **Service Bus** – Provision a queue reserved for automation (for example, `eshop-tests`). Enable PeekLock receives and keep `MaxDeliveryCount` at defaults; no purge jobs should run because tests abandon non-matching traffic. Use SAS or Azure AD credentials with Manage + Send + Listen permissions.
2. **Blob storage** – Provider tests rely on pre-existing containers and clean up only blobs whose names contain the lease id. Host Azure blob tests create temporary containers and delete them; ensure the account permits container create/delete.
3. **SQL cache/session/catalog** – Use Azure SQL or on-prem SQL Server and grant the test login database-level DDL permissions. Run the distributed cache DDL ahead of time (same schema/table the app uses). The SQL login must tolerate rapid database create/drop operations initiated from CI.

### Running the suites

```
# Provider checks (Service Bus, Blob, SQL cache)
dotnet test eShopLegacy.ProviderIntegrationTests --filter FullyQualifiedName~IntegrationTests -f net10.0 --logger trx --results-directory <path>

# Host regression checks (catalog, storage, session)
dotnet test eShopLegacyMVC.Host.Tests --filter "Catalog|Storage|Session" -f net10.0 --logger trx --results-directory <path>
```

Run both commands on Windows and Linux. Publish the TRX files, redact secrets from captured logs, and record the lease id, queue name and temporary database names so the owner can verify cleanup or investigate failures. When a platform lacks a required service, mark the job failed and note the missing prerequisite; falling back to mock providers is not permitted.

### Cleanup expectations

- **Service Bus** – Tests call `Complete` only for the lease-correlated message they created and `Abandon` everything else. No queue-level drain occurs.
- **Blob storage** – Provider tests delete only blobs whose names contain the lease id. Host Azure blob tests drop the temporary containers they created. Re-running with the same lease id removes any leftover provider blobs.
- **SQL** – Session and catalog tests drop the databases whose names include the lease id; cache tests remove only the specific cache keys they set.

Document any emulator limitations or provider outages in the CI handoff; integration evidence requires real Azure and SQL resources.***
