# Retirement notice

The MVC5 rollback app, its verifier, and the net472 targets have been retired.
The legacy rollback steps below no longer apply. Default catalog pictures now
live in `eShopLegacyMVC/Setup/Pics` for Blob transfer.

# Core production handoff

`eShopLegacyMVC` is the .NET 10 entry point; `eShopLegacyMVC.Legacy` and
`eShopLegacyMVC.Legacy.sln` remain the Windows MVC5 rollback application. This is
application composition, not authorization to execute production DDL, move live
files, or change traffic. Operators must approve those steps separately.

Read [task.md](task.md) for the evidenced schema-writer inventory and
[host-verification.md](host-verification.md) for commands, resource ownership,
HTTP exercises and the distinction between test coverage and runtime proof.

## Configuration and prerequisites

Supply secrets to the process from an approved secret store or protected service
environment. The JSON in the repository contains examples, not working
credentials. Environment names below work on both Windows and Linux (`__` maps
to `:`). Do not print connection strings, certificate passwords, authentication
cookies, or form tokens into evidence logs.

| Environment key | Required value / behavior |
| --- | --- |
| `DOTNET_ENVIRONMENT` | `Production` for deployed hosts; never `Development` to bypass encryption requirements. |
| `ASPNETCORE_URLS` | Approved HTTPS listening URL, or trusted reverse-proxy binding. |
| `ConnectionStrings__CatalogDBContext` | Shared catalog SQL Server database; alternatively `Catalog__ConnectionString` takes precedence. Runtime DML/sequence permissions only. |
| `ConnectionStrings__IdentityDBContext` | Existing Identity v2 database, compatible with the retained schema fingerprint. Separate schema owner confirmation is required. |
| `Catalog__UseMockData` | `false` for parity verification/production. `true` selects the mock catalog and null queue publisher, bypassing SQL initialization; it is not a service fallback or compatibility proof. |
| `Catalog__UseCustomizationData` | Select intentionally. `false` uses embedded default data; `true` reads the staged `Setup` files below. No requirement to force `true` in every production environment. |
| `Catalog__Queue__ConnectionString` | Service Bus connection string with Send rights to the approved queue. |
| `Catalog__Queue__QueueName` | Preprovisioned queue, not an MSMQ path. |
| `Catalog__Queue__Subject` | Omit to retain `New catalog item`; changing it requires consumer agreement. |
| `Catalog__Initialization__CommandTimeoutSeconds` | Default 120; applies to SQL commands. |
| `Catalog__Initialization__LockTimeoutSeconds` | Default 30; fail explicitly on contention/timeouts. |
| `Catalog__Initialization__ApplicationLockResource` | Default `eshop.catalog.initialization`; identical on all Core instances sharing the database. |
| `Storage__Documents__ConnectionString` / `Storage__Pictures__ConnectionString` | Storage connection strings accepted by `BlobContainerClient`, not bare SAS URLs. Use separately scoped credentials where supported; account keys are account-wide. |
| `Storage__Documents__ContainerName` / `Storage__Pictures__ContainerName` | Two distinct private containers; defaults `eshop-documents` / `eshop-pictures`. Provision and verify both before startup. |
| `Session__Cache__ConnectionString` | SQL cache connection, no in-memory fallback. |
| `Session__Cache__SchemaName` / `Session__Cache__TableName` | Provisioned cache table, defaults `dbo` / `CacheData`; identical on all Core instances. |
| `Session__Cache__ExpiredItemsDeletionIntervalSeconds` | Default 300; expiry is enforced on reads even before physical cleanup. |
| `Session__IdleTimeoutMinutes` | Default 20, aligned with sliding cache expiry; no automatic absolute session TTL. |
| `Session__Cookie__Name` | Default `.eShopLegacy.Session`, isolated from MVC5. All Core instances use the same name. |
| `Session__Cookie__HttpOnly` / `SecurePolicy` / `SameSite` | Defaults `true` / `Always` / `Lax`. Keep HTTPS; do not copy HTTP-only test settings into production. |
| `DataProtection__ApplicationName` | Stable Core-only discriminator, default `eShopLegacyMVC`; identical across Core instances and deployments. |
| `DataProtection__KeyDirectory` | Absolute durable shared path outside the application/publish tree, e.g. a restricted Windows mount or `/mnt/eshop-keys`. Relative/missing production configuration fails startup. |
| `DataProtection__KeyLifetimeDays` | Default 365; key expiry does not mean old cookies no longer need decryption. |
| `DataProtection__KeyEncryption__CertificatePath` / `CertificatePassword` | Mounted PFX including private key, password injected separately. Supported on both platforms. |
| `DataProtection__KeyEncryption__CertificateThumbprint` / `StoreName` / `StoreLocation` | Alternative installed private certificate; default store `My` / `LocalMachine`. The service identity needs private-key access. |
| `DataProtection__KeyEncryption__DecryptionCertificates__0__CertificatePath` / `CertificatePassword` | Previous private PFX for rotation; additional entries use indices 1, 2, etc. Each entry can instead use the thumbprint/store settings above. |

SQL Server, the provisioned SQL cache table, existing Identity schema, both Blob
containers and Service Bus queue are real prerequisites. The Blob adapter calls
`CreateIfNotExists`; a constrained runtime credential must be verified against
that behavior even when containers already exist. Never silently grant
account-wide management privileges to get past an outage. Queue receive/peek
rights belong to an independent verifier identity, not the runtime sender.

The pipeline installs the real Identity, storage, catalog and SQL-session modules.
Request correlation/logging surrounds production exception handling; static
files, en-US localization, routing, authentication, authorization, session and
metadata run before endpoints. `/error` accepts re-executed verbs and alone
exempts antiforgery; its view and metadata bypass do not depend on failed session
storage. Normal MVC posts remain protected. Catalog/API controllers retain
explicit attribute routes, including `/catalog`, `/api`, `/api/brands`,
`/api/files`, `/api/v1/files`, and named `/items/{catalogItemId:int}/pic`.

Razor is compiled by the Web SDK and published with `wwwroot` assets. Layout
order is Modernizr in the head, then jQuery, Bootstrap bundle, then page-specific
validation scripts. No System.Web bundler/telemetry module is installed in Core.
JSON console logs include activity/request scopes, URL/user-agent context,
completion status/duration, and provider/controller errors. The platform
ASP.NET Core activity remains available for a deployment's supported telemetry
collector; this change does **not** claim an Application Insights exporter is
configured or transmitting. Configure and verify that collector separately.
Never treat correlation IDs as trusted authentication data.

Behind TLS termination, configure the hosting platform's trusted forwarded-header
handling (or terminate HTTPS at Kestrel); verify the effective scheme, redirect
behavior, Secure cookies and public URLs before routing traffic. Do not enable
trust of arbitrary forwarded headers or leave direct backend access public.

## Seeds and non-destructive file transition

The Core provider reads `<content-root>/Setup/CatalogBrands.csv`,
`CatalogTypes.csv`, `CatalogItems.csv`, and `CatalogItems.zip`. Review/preserve
their UTF-8 content and archive before publish. Missing CSVs fall back to defaults;
missing ZIP with customization enabled fails. Invalid CSV/lookups/archive content
fails rather than reporting a successful import. Provision the SQL schema first;
startup initialization performs DML only under its initialization lock. On a
populated database it must preserve existing rows and allocations; verify this,
do not assume that flipping a seed flag replaces existing data.

The initializer's picture sink uploads archive pictures to the pictures container.
Blob writes are not part of SQL's transaction: failed initialization can leave
uploaded blobs; reruns can overwrite those names. Do not delete unrelated files
or claim distributed atomicity. Default images (`dummy.png`, `1.png` through
`12.png`) also need explicit transfer/verification; no missing-blob fallback is
invented. Staging CSV/ZIP files in Blob alone does not make the filesystem seed
provider read them.

Use the retained [Blob migration procedure](../tsk-01ma090x6bj388x3vdfxdr5492/blob-storage-migration.md)
for source UNC documents and legacy `Pics`, winners manifests, transfers and
SHA256 verification. Paths flatten to basenames, with overwrite semantics:
inventory case variants, Windows/Linux paths, nested archives and duplicate
basenames before selecting a winner. Record every collision decision; never
silently discard a source. Transfer reviewed winners only, preserve source
snapshots, compare each destination's length/hash/MIME, and test HTTP downloads
and pictures. There is no UNC/Blob dual-write implementation.

## Keys, cookies and secret rotation

Core authentication uses `.eShopLegacyMVC.Auth`; antiforgery uses
`.eShopLegacy.Antiforgery`; session uses `.eShopLegacy.Session` (path `/`, HttpOnly,
Secure, Lax by default). MVC5 retains OWIN cookies and `ASP.NET_SessionId` with
**InProc** state. Core and legacy formats/rings are isolated: routed cutover
requires a new Core sign-in/session; no legacy session transfer is promised.
Core instance switches/restarts require the same ring, private certificates,
discriminator, SQL cache and cookie settings. Session JSON fields are payload
values, not additional SQL table columns.

Restrict ring directory ACLs and certificate mounts/private keys to the Core
service identity; persist outside release directories and back up encrypted keys
and private certificates through the approved recovery process. Runtime rings
and PFX/passwords must never enter Git or published artifacts.

A delivery-generated **plaintext** development key was removed from source.
If any deployment used it, treat it as compromised: stop use of that ring, select
a new protected ring/discriminator and require reauthentication/new Core sessions.
Coordinate key revocation with the incident/operations owner; simply deleting a
Git file or re-encrypting that exposed key does not undo disclosure. Retained Git
history is not a safe key backup.

For routine certificate rotation, first deploy the next private certificate to
every Core instance while retaining the old private certificate. Configure the
old certificate(s) in `DecryptionCertificates`, select the next certificate for
encryption, and restart one canary against a **copy** of the ring. Verify old
authentication/session/antiforgery tokens and newly written encrypted keys across
both platforms and an instance restart before rollout. Keep earlier private
certificates/configuration available for every still-needed ring key and rollback
release; XML certificate identifiers alone cannot decrypt anything. Do not
delete old certificates/keys until the token lifetime, retained backups and
rollback requirements have been reviewed and recovery tested.

Rotate SQL, Blob and Service Bus secrets independently using overlapping
credentials where supported: issue replacement, deploy/restart, verify real
operations, then revoke old credentials. Never couple all rotations to one
certificate schedule or revoke before consumers are proven updated.

## Human-controlled cutover and rollback

1. Obtain deployment approvals and pass every [database gate](task.md). Record
   exact builds, schema fingerprints, service resource names and backup/PITR
   receipts. Build/package the rollback host and verify IIS loading first.
2. Start Core on its separate verification URL with production configuration.
   Pass [real-host verification](host-verification.md), including outages and
   storage/hash checks. Do not route traffic based only on `/health` or mock tests.
3. Pause document/catalog uploads at the transition boundary. Refresh the legacy
   winners manifest and perform the final UNC/Pics-to-Blob copy and hash check.
   Keep source snapshots; allow only the selected storage writer during transition.
4. An operator changes the front-door/IIS routing rule, with agreed canary/abort
   thresholds for errors, latency, queue failures and session/auth failures.
   No automatic percentage ramp or fixed soak time in this document authorizes
   cutover. Observe correlated logs and the verified telemetry collector.
5. For rollback, pause Core writes and export **Core-era** blobs to a quarantine
   folder on the legacy share and picture staging directory; compare hashes and
   reconcile basename collisions, then point the legacy configuration/content
   at the verified restored locations before switching traffic. Legacy does not
   consume imaginary "legacy Blob containers". Resume legacy writes only after
   verification; leave Core offline with its Blob configuration.
6. Roll back application/routing only. Keep the advanced additive SQL schema,
   Identity data, Blob data, original shares and protected keys. Never issue
   down-migrations, reset sequences, restore live databases/files destructively,
   or delete Core uploads as an application rollback. Before switching forward
   again, re-inventory and synchronize new legacy UNC/Pics writes into Blob.

No automatic legacy session interoperability, exactly-once queue delivery, or
cross-resource transaction is promised. Backup/PITR recovery is an explicitly
authorized DBA incident procedure, not the ordinary application rollback path.

## Parent handoff

Wave 3 still owns original `eShopLegacyMVC.Test` conversion and intentional
rollback isolation/repository target consolidation. **After that prerequisite**,
parent final validation must run exactly
`dotnet build eShopLegacyMVC.sln` and
`dotnet test eShopLegacyMVC.sln --logger trx --results-directory {results}`
on .NET 10 on **both Windows and Linux**, retaining meaningful tests. Do not
remove net472/MVC5 compatibility required by rollback. Targeted tests/publish or
cross-publishing a Linux RID on Windows do not satisfy those exact gates.

The latest inherited validation v6 reports a Windows solution build/publish,
but interrupted SQL-blocked solution tests, unavailable Linux/service proof and
pending IIS smoke. This revision's `test_report` and `artifacts/` logs record
its own results. Neither inherited reports nor the planned exercises below are
a claim that full parity or the parent final gates have passed.
