## Provider and host regression prerequisites

These settings make the provider/host regressions reproducible on Windows and Linux without draining shared Azure resources. Missing settings block the suites instead of skipping tests; configure them before running:

| Purpose | Environment variables | Notes |
| --- | --- | --- |
| Resource lease id | `ESHOP_TEST_RESOURCE_LEASE` | Required random, human-readable run id (for example, `eshop-ci-20240201-01`). Every queue message, blob name, and SQL object created by the tests is prefixed with this id so cleanup touches only owned resources. |
| Service Bus queue | `ESHOP_SERVICEBUS_CONNECTION_STRING`, `ESHOP_SERVICEBUS_QUEUE_NAME` | Queue must already exist on a Standard (or higher) namespace. Grant Manage + Send + Listen on the queue. Leave non-test traffic alone; the suites only settle messages that match the current lease id. |
| Blob storage containers | `ESHOP_BLOB_CONNECTION_STRING`, `ESHOP_BLOB_DOCUMENT_CONTAINER`, `ESHOP_BLOB_PICTURE_CONTAINER` | Containers must exist and accept create/list/delete + set-content-type permissions. The suites verify overwrite, MIME preservation, list normalization, and missing-blob failures, so avoid shared containers unless they are scoped by lease id. |
| SQL distributed cache | `ESHOP_SQLCACHE_CONNECTION_STRING`, `ESHOP_SQLCACHE_SCHEMA`, `ESHOP_SQLCACHE_TABLE` | The schema/table can be pre-provisioned or disposable, but the login must be able to create/drop the cache table if it is absent. |
| SQL session persistence | `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` | Points to an authorized SQL Server where the login can create/drop databases. The suite creates a unique database per run (prefixed by the lease id) and drops it afterward. Do not redirect sessions to LocalDB on shared machines. |

### Resource provisioning

1. **Service Bus** – Create a queue dedicated to automated tests (for example, `eshop-tests`). Autoforwarding, dead-lettering, and duplicate detection can remain at defaults. The tests require PeekLock receive with a 60-second lock; do not enable ReceiveAndDelete. No queue purge or cleanup job should touch the queue because test cleanup is correlation-based.
2. **Blob storage** – Use existing containers if they are already isolated by prefix. The tests create object names such as `integration-<lease>-<guid>.txt` and `pictures/<lease>-<guid>.png` and delete those names only. Both containers must permit concurrent writers.
3. **SQL cache/session** – Provide an Azure SQL or on-prem SQL Server reachable from both Windows and Linux agents. The login must have `CREATE DATABASE`, `ALTER`, and `DROP` on the target server for the session suite, and `CREATE TABLE` within the distributed cache database/schema. No schema changes are applied to production databases.

### Running the suites

```
# Provider checks (Service Bus, Blob, SQL cache)
dotnet test eShopLegacy.ProviderIntegrationTests --filter FullyQualifiedName~IntegrationTests -f net10.0

# Host regression checks (catalog, storage, session)
dotnet test eShopLegacyMVC.Host.Tests --filter "Catalog|Storage|Session" -f net10.0
```

Collect the TRX artifacts from both Windows and Linux runs. When a platform lacks one of the required services, mark the job failed and note the missing prerequisite; falling back to mock implementations is not permitted.

### Cleanup expectations

- Service Bus tests complete only the messages they create and abandon everything else. No shared queue draining occurs.
- Blob tests delete only blobs whose names contain the lease id. If cleanup fails, re-run with the same lease id to remove the leftovers.
- SQL session tests drop the database that matches the lease id suffix. Ensure the login retains `DROP DATABASE`.

Document any emulator limitations or provider outages in the runbook for the CI owner; real Azure resources are required for integration evidence.
