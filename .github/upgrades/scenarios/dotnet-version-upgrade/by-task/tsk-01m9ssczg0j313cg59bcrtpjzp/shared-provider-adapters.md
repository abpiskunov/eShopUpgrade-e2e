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
- Cancellation tokens propagate directly to `ServiceBusSender.SendMessageAsync`.
- The adapter **does not** implement retries, exactly-once guarantees, or dead-letter handling; consumers own that policy.

**Provisioning/checks**

1. Create a namespace + queue in the desired region (Standard tier is sufficient). Example CLI:
   ```bash
   az servicebus namespace create -g <rg> -n <namespace> --sku Standard
   az servicebus queue create -g <rg> --namespace-name <namespace> -n eshop-new-items
   ```
2. Generate a SAS policy with send-only rights and store the connection string in Key Vault/KeyChain; inject via `CatalogItemQueueOptions.ConnectionString` (user secrets, ASP.NET Core config, or encrypted Web.config on legacy host).
3. Integration tests must point at a disposable queue. Missing credentials are blockers – do not report success without a real send/receive check.

## Azure Blob Storage (documents & pictures)

| Item | Documents | Pictures |
| --- | --- | --- |
| Contract | `IDocumentStorage` | `IPictureStorage` |
| Options | `DocumentBlobStorageOptions` | `PictureBlobStorageOptions` |
| Adapter | `AzureBlobDocumentStorage` | `AzureBlobPictureStorage` |

- Containers are distinct to keep access policies minimal (e.g., `eshop-documents`, `eshop-pictures`).
- Uploads use `NamedStreamUpload`; the caller owns the stream lifetime. The adapter seeks to the beginning when possible but never disposes the provided stream.
- File names are normalized through `FileNameNormalizer`:
  - Windows and Unix paths are collapsed to basenames (`c:\temp\foo.txt` → `foo.txt`).
  - Path traversal (`../foo`, `..\foo`) or invalid characters throw immediately.
- `ListAsync` returns sorted basenames to preserve the original UNC semantics.
- Uploads overwrite the same basename atomically (matching the previous UNC behavior).
- Downloads return a `StoredFileDownload` that owns the blob stream; callers must dispose it to free the network connection.
- Missing blobs raise `FileNotFoundException` – there is no synthetic fallback for pictures (matches current dummy.png behavior).

**Provisioning/checks**

1. Create two containers with `Private` access (`az storage container create --name eshop-documents --account-name <acct>` etc.). Grant scoped SAS tokens per container rather than full account keys when possible.
2. Existing UNC content can be migrated with `AzCopy`:
   ```bash
   azcopy copy '\\server\eshop\docs\*' 'https://<acct>.blob.core.windows.net/eshop-documents?<sas>' --recursive
   ```
3. Store connection strings/SAS URIs in Key Vault or user secrets; map them to the new options classes in both hosts. Do not commit secrets.
4. Integration tests must run against temporary containers; delete them after the run to avoid residual PII.

## SQL Server distributed cache

| Item | Value |
| --- | --- |
| Contract/options | `SqlServerCacheOptions` |
| Registration helper | `SqlServerCacheRegistration` (`BuildOptions`, `CreateCache`) |
| Behavior | Applies sliding & absolute expirations (defaults: 20-minute sliding, 5-minute cleanup interval). |

- `BuildOptions` returns an `Action<DistributedSqlServerCacheOptions>` that can be passed directly to ASP.NET Core’s `AddDistributedSqlServerCache`. `CreateCache` builds an `IDistributedCache` instance for legacy hosts (e.g., register with Autofac).
- Only the connection string, schema, and table names are required; the helper validates durations so we get early failures instead of runtime misconfigurations.
- Provision the cache table once per environment (no per-request creation):
  ```bash
  dotnet sql-cache create "Server=tcp:<server>.database.windows.net,1433;Database=<db>;User ID=<user>;Password=<pwd>;" dbo EShopCache
  ```
- Grant the executing identity CRUD rights on that table only (least privilege). Clear entries with `DELETE FROM dbo.EShopCache WHERE ExpiresAtTime < SYSUTCDATETIME()` if needed.

## Configuration/secret guidance

- **Secret flow:** use environment-specific stores (User Secrets for local Core, encrypted Web.config/appSettings or Azure App Configuration for legacy). Never check in connection strings, SAS tokens, or SQL credentials.
- **UseMockData / UseCustomizationData:** these flags continue to live in Web.config/appsettings. Document/picture adapters respect whatever files currently exist; UseCustomizationData can still seed CSV/zip data by uploading to the new containers before running the initializer. UseMockData bypasses the catalog store entirely, so queue/blob/cache wiring should still be configured but may remain idle.
- **Least privilege:** create separate service principals/SAS keys for queue send, doc container RW, pic container read/write, and SQL cache CRUD. Rotate keys regularly; document rotation steps alongside connection-string injection.
- **Cleanup:** automation should delete temporary containers/queues created for integration tests. Production cleanup uses lifecycle policies on blob containers plus queue TTL settings at the namespace level.

## Required verification

1. **Service Bus** – send a `CatalogItem` payload to an isolated queue; verify the body/subject via Service Bus Explorer or `az servicebus queue receive`.
2. **Blob storage** – upload/list/download against disposable containers, covering basename normalization and overwrite semantics.
3. **SQL cache** – run `CreateCache` or `AddDistributedSqlServerCache` against a local/CI SQL Server instance and confirm both sliding and absolute expirations work (e.g., by reading the `ExpiresAtTime` column).

If credentials are unavailable for a run, record the missing secret/service as a blocker in the execution report instead of skipping verification.
