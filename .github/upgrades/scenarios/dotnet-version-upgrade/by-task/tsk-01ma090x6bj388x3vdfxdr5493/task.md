# SQL-backed Core session: setup and composition handoff

This module targets .NET 10 in the named `eShopLegacyMVC` host. It does not wire `Program.cs`, modify the shared layout/imports, change central manifests, or change the retained MVC5 application. Final composition owns startup, shared layout, and production data-protection configuration. The session view names its model explicitly, without requiring shared Razor imports.

## Registration and middleware order

Reuse `eShopLegacy.Utilities.Caching.SqlServerCacheRegistration` and the validated shared `SqlServerCacheOptions`. Call the real module once; do not register another `IDistributedCache` afterward:

```csharp
builder.Services.AddControllersWithViews();
builder.Services.AddSqlServerSessionModule(options =>
{
    options.Cache.ConnectionString = configuration.GetConnectionString("SessionCache");
    options.Cache.SchemaName = "dbo";
    options.Cache.TableName = "EShopCoreSession";
});
builder.Services.AddDataProtection()
    .SetApplicationName("eShopLegacyMVC.Core")
    .PersistKeysToFileSystem(sharedPersistentKeyDirectory);

// After error handling / forwarded headers, before MVC endpoints:
app.UseRouting();
app.UseSession();
app.UseSessionMetadataInitialization();
// Authentication / authorization and endpoint mapping follow.
```

The example requires the `eShopLegacyMVC.Session`, `Microsoft.AspNetCore.DataProtection`, and `Microsoft.Extensions.DependencyInjection` namespaces. `sharedPersistentKeyDirectory` is a `DirectoryInfo` for a mounted persistent directory accessible to all Core instances. Final composition must protect keys at rest using an appropriate shared certificate or key-management provider and restrict key-ring access to the application identity. The key directory is not temporary storage or an instance-local ephemeral filesystem.

Use the same application name, key ring, session cookie name/path/domain/security settings, SQL database/schema/table, and idle timeout on every instance and after restart. Default cookie: `.eShopLegacy.Session`, path `/` (Core default), HttpOnly, SameSite=Lax, Secure=Always, essential, and no persistent cookie lifetime. Production requires HTTPS, including correct forwarded-header handling behind TLS termination. The test host alone uses Secure=None over TestServer HTTP. A browser restart need not retain this session cookie; host restarts with an existing client cookie are supported.

Idle timeout and SQL sliding expiration are explicitly aligned at 20 minutes by default. Changing `IdleTimeout` changes both; no session absolute TTL is applied. SQL expiry determines absence even before physical cleanup, whose shared default interval is five minutes. Cookies can outlive expired SQL rows: a request then initializes new metadata and an absent DemoItem; do not assume every expiry must rotate the cookie or cache row ID.

## State and UI contract

`ISessionStateManager.LoadAsync(HttpContext.Session, cancellationToken)` returns `SessionState` with `Metadata.MachineName`, `Metadata.SessionStartTimeUtc`, and nullable `DemoItem`. The composition-owned shared layout can consume this service/state; it must not manufacture metadata from the machine serving the current request.

Metadata is stored once under `SessionMetadata` as typed UTF-8 JSON, after asynchronous `ISession.LoadAsync`. `DateTimeOffset` JSON stores the full timestamp precision and UTC offset without culture-dependent conversions; the session view renders round-trip `"O"` format. The initial machine name and timestamp remain unchanged on later requests and instance switches. DemoItem is typed JSON under `SessionDemoItem`, with nullable integer/string fields. An initially absent DemoItem is legitimate and renders empty inputs.

GET/POST `/aspnet-session` and the existing `/AspNetSession` and `/AspNetSession/Index` aliases render `Views/AspNetSession/Index.cshtml` using `SessionPageViewModel`. POST retains antiforgery and prefixed `DemoItem` fields. Invalid model binding re-renders validation without replacing stored DemoItem. JSON corruption, invalid/null metadata, and store errors propagate rather than becoming empty values. Initialization and successful POST explicitly await `CommitAsync` before reporting persistence; the outer error handler must log/surface failures, not convert them into successful persistence responses.

Core session is non-locking, coherent, and last-writer-wins. Concurrent requests may overwrite one another, including simultaneous initialization; this module introduces no distributed request lock, transaction across requests, or exactly-once guarantee.

MVC5 and Core session cookies/formats are isolated. Routing a legacy client to Core starts a new Core session; no transparent interoperability or legacy value transfer is promised.

## Schema writers and operational ownership

| Domain / writer | Execution and evidence | Ownership boundary |
| --- | --- | --- |
| Catalog additive SQL deployment | `eShopLegacy.Common/Resources/Sql/Catalog.Schema.sql:7` and the Ops `CatalogSchemaDeploymentJob` documented in `../tsk-01m9ssczg0j313cg59bcrtpjzr/catalog-sequencing-and-initialization.md:5` | Existing sole catalog DDL owner, per the accepted `catalog-schema-owner` answer. Neither Core nor legacy startup applies catalog DDL. |
| Retained legacy catalog initializer | `eShopLegacyMVC.Legacy/Global.asax.cs:85` calls `Database.SetInitializer<CatalogDBContext>(null)` | Disabled at startup; legacy stays a catalog DML-only consumer. |
| SQL cache table provisioning | Controlled `dotnet sql-cache create` operation documented in `../tsk-01m9ssczg0j313cg59bcrtpjzp/shared-provider-adapters.md`, SQL Server distributed cache section | Environment Ops/DBA provisioning operator owns the session-cache table, separately from the catalog job. Core runtime registers a provider, not a table creator. |
| Session test database/table/trigger | `eShopLegacyMVC.Host.Tests/Session/SqlServerTestDatabase.cs`, `SqlServerCacheTableManager.cs`, and `SqlServerSessionTests.cs` | Test identity only, explicitly authorized disposable server; uniquely named `eshop_session_*` database. Never a live table. |

Provision the session table once before deploying the module, using the compatible `dotnet-sql-cache` tool under an Ops/DBA provisioning identity:

```text
dotnet sql-cache create "<provisioning connection from secure configuration>" dbo EShopCoreSession
```

Do not put credentials in source, logs, or shared shell history. Confirm the target database before execution; do not automatically recreate or modify a live table. Grant the runtime identity `SELECT`, `INSERT`, `UPDATE`, and `DELETE` on this cache table only, because the provider also removes expired rows. No `db_owner`, `db_ddladmin`, catalog DDL, startup `Migrate`, or `EnsureCreated`. Catalog application identities remain DML-only. Identity schema ownership is unchanged and outside this task. No schema contraction, migration-ledger merge, or competing catalog runner is introduced.

Ops must verify backup/restore and live-schema compatibility before opening a shared production database window. Those operational checks are not claimed by these tests. Roll back application code, not catalog schema. Legacy rollback uses its own session; Core rollback must retain compatible Core keys/configuration and stored JSON contracts.

## Focused verification and approved SQL follow-up

```text
dotnet build eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj
dotnet test eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj --filter FullyQualifiedName~SessionStateManagerTests
dotnet test eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj --filter FullyQualifiedName~SqlServerSessionTests --logger "trx;LogFileName=session-sql.trx"
```

Before the SQL command, securely set `ESHOP_SESSION_TEST_SQL_CONNECTION_STRING` to a server explicitly authorized for disposable database creation/deletion. Tests override the database name with a generated `eshop_session_<guid>`, create `dbo.CacheData`, and clean up that database only. The test identity needs create/drop database and table/trigger rights; this is not the production runtime identity. On Windows an already installed LocalDB may be used explicitly; on Linux use an authorized SQL Server endpoint. There is no automatic LocalDB/container/memory fallback, no silent skip, and no new package/central-manifest dependency: SQL inspection uses the existing SQL client transitively supplied by the host's EF Core dependency.

Install `dotnet-sql-cache` 10.0.0 in an approved tool directory using `dotnet tool install dotnet-sql-cache --version 10.0.0 --tool-path <tools-directory>` and add that directory to the test process's `PATH`; verify `dotnet sql-cache --help` before running. The earlier execution installed and checked the tool under its sandbox's retained `artifacts/tools`, without global/admin installation. Final validation must establish tool availability on its own runner as well as an authorized SQL endpoint.

The SQL suite composes two Core TestServer instances with shared persistent file keys and explicit application name, independent cookie jars, host disposal/restart, five-second test expiry, and real SQL row/expiry assertions. It records active/expired/renewed SQL IDs, timestamps, and sliding durations in MSTest/TRX output. Payload-write failure uses a trigger in the disposable database that rejects only `UPDATE(Value)`/inserts; successful loads can still refresh expiry. The test checks the thrown SQL error originates in `SaveDemoItemAsync`, then checks DemoItem was not persisted. Missing-table SQL reads test load-outage visibility separately.

Unit-only `InMemorySession` proves JSON/metadata contracts, not SQL persistence. The earlier full host-test run passed 11 contract/health cases; all 10 SQL cases stopped in class initialization before HTTP assertions because no authorized SQL connection was configured. The attempted LocalDB run also found its executable/runtime absent. These results do not prove SQL acceptance.

The answered `session-sql-validation-infrastructure` question on 2026-12-16 at 22:46:19 UTC explicitly approves retaining the implementation and passing build/contract evidence, with no SQL Server or LocalDB installation/configuration for this task. It defers the 10 SQL HTTP scenarios to the **Final validation stage**, consistent with the earlier Wave 1 infrastructure decision. Their absence is an environment-limited follow-up, not a code failure of this child; do not silently skip them or label SQL persistence verified.

Final validation must run the SQL command above against an authorized disposable database and retain the TRX SQL row/expiry evidence. The deferred scenarios cover initial view/empty DemoItem, JSON HTTP round-trip, unchanged metadata across requests/instances, restart persistence, client isolation, idle expiry/new metadata, antiforgery rejection, invalid POST preservation, load outages, and successful load followed by explicit failed payload commit. Shared persistent keys and consistent Core configuration remain prerequisites. Production startup/shared-layout composition remains with its designated owner.
