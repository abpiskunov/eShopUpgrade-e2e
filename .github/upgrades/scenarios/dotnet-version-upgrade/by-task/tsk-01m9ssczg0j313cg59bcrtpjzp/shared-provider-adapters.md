# Shared provider adapters (Wave 1, task tsk_01M9SSCZG0J313CG59BCRTPJZP)

This task introduces host-neutral adapters that both the legacy ASP.NET MVC host and the new ASP.NET Core host can share. The contracts live in **eShopLegacy.Common**; the concrete Azure/SQL implementations live in **eShopLegacy.Utilities**. Future host work should depend only on the contracts.

## Azure Service Bus queue (catalog item created)

| Item | Value |
| --- | --- |
| Entry point | `eShopLegacy.Utilities.Messaging.ServiceBusCatalogItemQueuePublisher` |
| Contract | `eShopLegacy.Common.Messaging.ICatalogItemQueuePublisher` |
| Options | `CatalogItemQueueOptions` (connection string, queue name, subject – defaults to `"New catalog item"`) |

- The adapter serializes the persisted `CatalogItem` as JSON (`application/json`) and sets the queue subject/label to `CatalogItemQueueOptions.Subject`. A `catalogItemId` application property is also emitted for quick filters.
- Validation happens up front: missing connection strings, queue names or catalog items throw before hitting Azure.
- Cancellation tokens propagate directly to `ServiceBusSender.SendMessageAsync`. The adapter owns the injected `ServiceBusSenderAdapter` lifetime; register it as a singleton so both hosts reuse the underlying AMQP link instead of creating one per request.
- Azure’s Service Bus SDK already applies the default exponential retry policy defined by `ServiceBusRetryOptions` (Mode=Exponential, Delay=0.8 seconds, MaxDelay=60 seconds, MaxRetries=3 for four total attempts, TryTimeout=60 seconds). The adapter **does not** add custom retry, exactly-once guarantees, or dead-letter handling; consumers own that policy and must dispose the publisher when they shut the host down.

**Provisioning/checks**

1. Create a namespace + queue in the desired region (Standard tier is sufficient). Example CLI:
   ```bash
   az servicebus namespace create -g <rg> -n <namespace> --sku Standard
   az servicebus queue create -g <rg> --namespace-name <namespace> -n eshop-new-items
   ```
2. Generate a SAS policy with send-only rights and store the **connection string** (not a raw SAS URI) in Key Vault/KeyChain; inject via `CatalogItemQueueOptions.ConnectionString` (user secrets, ASP.NET Core config, or encrypted Web.config on legacy host).
3. Integration tests must point at a disposable queue. Missing credentials are blockers – do not report success without a real send/receive check.

## Azure Blob Storage (documents & pictures)

| Item | Documents | Pictures |
| --- | --- | --- |
| Contract | `IDocumentStorage` | `IPictureStorage` |
| Options | `DocumentBlobStorageOptions` | `PictureBlobStorageOptions` |
| Adapter | `AzureBlobDocumentStorage` | `AzureBlobPictureStorage` |

- Containers are distinct to keep access policies minimal (e.g., `eshop-documents`, `eshop-pictures`).
- Uploads use `NamedStreamUpload`; the caller owns the stream lifetime. The adapter seeks to the beginning when possible but never disposes the provided stream, and integration tests verify the stream stays open on success, cancellation, and failures.
- File names are normalized through `FileNameNormalizer`:
  - Windows and Unix paths are collapsed to basenames (`c:\temp\foo.txt` → `foo.txt`).
  - Path traversal (`../foo`, `..\foo`) or invalid characters throw immediately using a platform-neutral invalid-character set, so `bad*.txt`/`file:stream` are rejected on both Windows and Linux.
- `ListAsync` returns sorted basenames to preserve the original UNC semantics.
- Uploads overwrite the same basename atomically (matching the previous UNC behavior).
- Downloads return a `StoredFileDownload` that owns the blob stream; callers must dispose it to free the network connection.
- Missing blobs raise `FileNotFoundException` – there is no synthetic fallback for pictures (matches current dummy.png behavior).

**Provisioning/checks**

1. Create two containers with `Private` access (`az storage container create --name eshop-documents --account-name <acct>` etc.). `AzureBlobContainer` currently builds a `BlobContainerClient(connectionString, containerName)`, so provide a storage-account connection string (Key Vault secret, App Config, etc.). Shared access keys apply to the entire storage account; to scope access per container, issue service SAS tokens restricted to that container or assign RBAC roles for each adapter.
2. Existing UNC content can be migrated with `AzCopy` by enumerating files and uploading them with their basenames (AzCopy no longer supports a `--flatten` flag):
   ```powershell
   Get-ChildItem '\\server\eshop\docs' -File -Recurse | ForEach-Object {
       $name = $_.Name
       azcopy copy $_.FullName "https://<acct>.blob.core.windows.net/eshop-documents/$name?<sas>" --overwrite=ifSourceNewer
   }
   ```
   Run a second pass for pictures (pointing at the picture share and the `eshop-pictures` container) so the catalog thumbnails arrive alongside the documents. Identical basenames intentionally overwrite the existing blob, matching the UNC semantics. The initializer has **not** been changed to pull CSV/zip seeds from blob storage yet; uploading them now simply stages the files for future host wiring. Until that change ships, hosts must continue to place the seed files on disk when `UseCustomizationData` is enabled.
3. Store connection strings in Key Vault or user secrets; map them to the new options classes in both hosts. Do not commit secrets.
4. Integration tests must run against temporary containers; delete them after the run to avoid residual PII. The included MSTest project automatically deletes blobs it creates.

## SQL Server distributed cache

| Item | Value |
| --- | --- |
| Contract/options | `SqlServerCacheOptions` |
| Registration helper | `SqlServerCacheRegistration` (`BuildOptions`, `CreateCache`) |
| Behavior | Sliding expiration default (20 minutes) plus a 5-minute cleanup interval. Absolute expirations are configured per entry via `DistributedCacheEntryOptions`. |

- `BuildOptions` returns an `Action<SqlServerCacheOptions>` suitable for ASP.NET Core’s `AddDistributedSqlServerCache`. `CreateCache` builds an `IDistributedCache` instance for legacy hosts (e.g., register with Autofac).
- Only the connection string, schema, and table names are required; the helper validates durations so we get early failures instead of runtime misconfigurations.
- `CreateEntryOptions` converts the shared configuration into per-entry `DistributedCacheEntryOptions` so the hosts can apply absolute expiration windows on writes even though the provider itself only exposes sliding defaults.
- Provision the cache table once per environment (no per-request creation):
  ```bash
  dotnet sql-cache create "Server=tcp:<server>.database.windows.net,1433;Database=<db>;User ID=<user>;Password=<pwd>;" dbo EShopCache
  ```
- Grant the executing identity CRUD rights on that table only (least privilege). Clear entries with `DELETE FROM dbo.EShopCache WHERE ExpiresAtTime < SYSUTCDATETIME()` if needed.

## Configuration/secret guidance

- **Secret flow:** use environment-specific stores (User Secrets for local Core, encrypted Web.config or Azure App Configuration for legacy). Each adapter expects full connection strings: Service Bus shared access keys, storage account connection strings, and SQL connection strings. Inject them through `CatalogItemQueueOptions`, `DocumentBlobStorageOptions`, `PictureBlobStorageOptions`, and `SqlServerCacheOptions`. SAS URLs alone do not work because the adapters construct SDK clients from connection strings. Never commit secrets or transformation files containing values.
- **UseMockData / UseCustomizationData:** these flags still drive whether the catalog pulls seeded CSV/zip data from disk. Uploading the CSV/zip payloads into blob storage today simply preserves them for future host wiring; the current importer still reads from its configured filesystem path. UseMockData bypasses the catalog store but should keep provider configuration wired up so operators can flip the flags without redeploying.
- **Least privilege:** create separate service principals or SAS keys for queue send, documents container RW, pictures container RW, and SQL cache CRUD. Grant SQL logins rights only to the cache table. Rotation plans should cover each of these secrets independently.
- **Adapter lifetime and cleanup:** the Service Bus publisher (`ServiceBusClient`/`ServiceBusSender`) implements `IAsyncDisposable` and should be registered as a singleton so hosts can dispose it once during shutdown. `AzureBlobDocumentStorage` and `AzureBlobPictureStorage` do not expose a disposal contract; callers instead dispose the `StoredFileDownload` stream returned by `DownloadAsync`. Document/picture cleanup happens via blob lifecycle policies; queues rely on namespace TTL. Temporary containers, queues, and cache rows provisioned for integration tests must be cleaned up immediately after each test run.
- **Session boundary:** the new SQL cache adapters do **not** provide interoperability with legacy ASP.NET session cookies or values. Future host work must continue to initialize `DemoItem`, `MachineName`, `SessionStartTime`, and related values explicitly per host/environment.

## Required verification

1. **Service Bus** – send a `CatalogItem` payload to an isolated queue; verify the body/subject via Service Bus Explorer or `az servicebus queue receive`.
2. **Blob storage** – upload/list/download against disposable containers, covering basename normalization and overwrite semantics.
3. **SQL cache** – run `CreateCache` or `AddDistributedSqlServerCache` against a local/CI SQL Server instance and confirm both sliding and absolute expirations work (e.g., by reading the `ExpiresAtTime` column).

If credentials are unavailable for a run, record the missing secret/service as a blocker in the execution report instead of skipping verification.

### Integration test harness

`eShopLegacy.ProviderIntegrationTests` exercises the live adapters against Azure resources. Run it separately from the unit test suite because it touches external services:

```bash
dotnet test eShopLegacy.ProviderIntegrationTests -c Release
```

Required environment variables:

| Purpose | Variables |
| --- | --- |
| Service Bus | `ESHOP_SERVICEBUS_CONNECTION_STRING`, `ESHOP_SERVICEBUS_QUEUE_NAME` |
| Blob storage | `ESHOP_BLOB_CONNECTION_STRING`, `ESHOP_BLOB_DOCUMENT_CONTAINER`, `ESHOP_BLOB_PICTURE_CONTAINER` |
| SQL cache | `ESHOP_SQLCACHE_CONNECTION_STRING`, `ESHOP_SQLCACHE_SCHEMA`, `ESHOP_SQLCACHE_TABLE` |

Tests fail fast with a clear `"Set the <VAR>"` message when any variable is missing so the run blocks instead of producing a false success. Queue/container resources should be disposable; the tests delete blobs they create and rely on Service Bus receive-and-delete to keep queues clean. SQL cache tests remove the keys they insert after verifying sliding and absolute expirations.
