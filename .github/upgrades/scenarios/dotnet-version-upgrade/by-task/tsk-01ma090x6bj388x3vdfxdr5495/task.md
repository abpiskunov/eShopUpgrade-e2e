# Shared database admission gates and writer inventory

Both hosts are catalog/Identity **DML** consumers; legacy remains capable of
writes during rollback. The accepted `catalog-schema-owner` answer of
2026-12-16 selects the Ops-run **CatalogSchemaDeploymentJob**, consuming the shared
additive SQL bundle, as the only catalog DDL owner. This is SQL-first, not a
handover to EF Core. No EF Core migrations, snapshot or ledger is introduced;
preserve EF6 history without copying/merging it.

The inventory below comes from repository searches of both hosts, libraries,
tools, tests and SQL resources. "Disabled" and "test only" are distinctions from
a deployable production writer, not permission to activate them.

| Writer / capability | Evidence (`path:line`, repository-relative) | Execution and ownership |
| --- | --- | --- |
| Additive catalog SQL deployment bundle | `eShopLegacy.Common/Catalog/Seeding/CatalogSchemaScripts.cs:13`; `eShopLegacy.Common/Resources/Sql/Catalog.Schema.sql:7,10,13` | Ops CatalogSchemaDeploymentJob only. Bundle serializes deployment with an application lock and transaction; application startup never calls it. |
| Catalog hi/lo DDL | `eShopLegacy.Common/Resources/Sql/dbo.catalog_hilo.Sequence.sql:5`; `eShopLegacy.Common/Resources/Sql/dbo.catalog_brand_hilo.Sequence.sql:5`; `eShopLegacy.Common/Resources/Sql/dbo.catalog_type_hilo.Sequence.sql:5` | Guarded sequence creation in the same controlled bundle. Preserve existing allocations and increment 10; never reset a populated sequence. |
| Retained EF6 initializer capability | `eShopLegacyMVC.Legacy/Models/Infrastructure/CatalogDBInitializer.cs:7` | `CreateDatabaseIfNotExists` capability is preserved for rollback compatibility, **disabled** by `eShopLegacyMVC.Legacy/Global.asax.cs:85`. Do not invoke it manually against the shared database. |
| Legacy Identity initialization | `eShopLegacyMVC.Legacy/Global.asax.cs:86` | EF6 Identity initializer disabled. Existing Identity schema provisioning remains separately operator-controlled; exact sanctioned external runbook/identity must be confirmed before deployment, not invented as a new team/job. |
| Core catalog registration | `eShopLegacyMVC/Catalog/CatalogServiceCollectionExtensions.cs:119` | Registers initialization service/hosted service, DML only. No `Database.Migrate` or `EnsureCreated` in production Core paths. |
| Core Identity registration | `eShopLegacyMVC/Identity/IdentityServiceCollectionExtensions.cs:24` | SQL DbContext registration only, no schema creator. Preserve existing Identity columns/indexes. |
| SQL cache provisioning | `../tsk-01ma090x6bj388x3vdfxdr5493/task.md:52,58`; `eShopLegacyMVC.Host.Tests/Session/SqlServerCacheTableManager.cs:46` (compatible table shape, test-only DDL) | Separate Ops/DBA cache provisioning identity runs `dotnet sql-cache create` once on the approved database/table. Catalog job does not own it. |
| Session payload writer | `eShopLegacyMVC/Session/SessionStateManager.cs:47,60` | Runtime `ISession` writes JSON values inside cache `Value`. SQL columns remain `Id`, `Value`, `ExpiresAtTime`, `SlidingExpirationInSeconds`, `AbsoluteExpiration`; metadata is not DDL. |
| Legacy session configuration | `eShopLegacyMVC.Legacy/Web.config:40` | InProc, not the Core SQL cache. No shared session schema/format promised. |
| Disposable session database/table | `eShopLegacyMVC.Host.Tests/Session/SqlServerTestDatabase.cs:84`; `eShopLegacyMVC.Host.Tests/Session/SqlServerCacheTableManager.cs:46` | Test-owned `eshop_session_<guid>` database only. Creation/deletion requires explicitly approved test server permissions. |
| Disposable Identity schema | `eShopLegacyMVC.Host.Tests/Infrastructure/IdentitySchemaScripts.cs:6,12,28,37,45` | Test fixture only; not the production provisioning owner. |
| SQLite test schema | `eShopLegacyMVC.Host.Tests/HostApplicationFactory.cs:105` | `EnsureCreated` only in a test-owned in-memory SQLite store. Not host startup DDL or SQL compatibility proof. |
| Disposable catalog schema/drift probes | `eShopLegacy.Shared.Tests/Catalog/Integration/CatalogIntegrationTests.cs:25,62` | Test deployment and intentionally incompatible ALTER in a generated disposable database, never production. |
| Legacy verifier | `tools/LegacyIdentityVerifier/Program.cs:18` | Initializer disabled; fingerprint/password verifier, not a production schema runner. |

Search found no additional production DbMigrator/migrate.exe, EF Core migration
runner, DACPAC/SqlPackage, DbUp/Flyway/Liquibase or host `EnsureCreated` writer.
External infrastructure is not in this repository: Ops must inventory deployed
jobs/scripts and confirm they all obey the recorded single-owner boundary.
Shared libraries' older EF6 seeding/sequence APIs are retained compatibility
capabilities, not authorized competing runners.

## Admission gates (record receipts, not checkmarks without evidence)

1. Record server/database identities and both models' live table, column, price
   precision, FK/delete behavior, hi/lo sequence and Identity index fingerprints.
   Run `CatalogSchemaScripts.Preflight` with the approved read/provisioning
   identity. A failed preflight stops deployment; remediate with the owner.
2. Confirm both legacy initializers remain disabled and neither host's deployed
   startup applies migrations/EnsureCreated. Disable competing scheduled DDL
   jobs. CatalogSchemaDeploymentJob must not overlap itself or another writer.
3. DBA takes the approved full/log backup chain; restore to a **separate recovery
   database/server** to a chosen point in time. Run integrity checks and compare
   catalog row counts, IDs, representative prices/FKs, Identity metadata and
   expected timestamped writes. Record backup IDs, restore target/time, checks,
   operator and recovery duration. "Backups configured" is not PITR proof.
4. Restrict DDL to the single catalog deployment identity. Both application
   logins need catalog/Identity DML plus required sequence access and
   initialization application-lock permissions, not `db_owner` or `db_ddladmin`.
   Cache runtime gets SELECT/INSERT/UPDATE/DELETE on its table only (including
   expiry cleanup); cache DDL belongs to its separate provisioner. Verify actual
   grants and failed unauthorized DDL attempts on a test clone.
5. Deploy reviewed **additive-only** SQL first, independently of application
   binaries, and rerun fingerprints/preflight and both-host DML checks. No drop,
   rename, narrowing, sequence reset, new uniqueness on existing writers or
   non-null column without compatible defaults. Review locking/edition support
   for index/type changes rather than assuming they are online.
6. For any future expanded representation: expand, deploy dual-write to **all**
   writers, then race-safe backfill, verify, read-switch and soak. Contraction
   waits until every legacy consumer is retired. No contraction is authorized
   by this task.
7. Verify prior application binaries against the **advanced** schema on a clone.
   Record Core and legacy reads/inserts/updates/deletes and retained authentication.
   Code rollback never means automatic down-migration, destructive database
   restore, or dropping an EF ledger.

Cache-table provisioning and Identity schema confirmation are independent
deployment gates; neither is silently included in catalog ownership. The
non-destructive file/traffic rollback procedure is in
[production-handoff.md](production-handoff.md).
