# Upgrade planning outline for tsk_01M9SPDE3NCVC703ZFKV7PK6KV

## Inputs and decisions

- Assessment `assessment_01M9SPKM81QGN6Y0514NQPM8XJ` (stage `tsk_01M9SPDE3NCVC703ZFKV7PK6KT`) covered all four project nodes and documented the MSMQ, System.Web and BinaryFormatter blockers (see `.github/upgrades/scenarios/dotnet-version-upgrade/assessment/projects/*.md` summarized in art_01M9SPZZ0C1GBXNCBJZV0CHAGC).
- Interview answers (ask_user keys) lock the cross-platform choices:
  - `msmq-replacement`: **Azure Service Bus queue** for the “New catalog item” publisher in `CatalogController.QueueItemCreatedMessage` (`eShopLegacyMVC/Controllers/CatalogController.cs`, MessageQueue usage at lines 63-84).
  - `storage-provider`: **Azure Blob Storage containers** replacing UNC/LogonUser flows in `Services/FileService` and `DocumentsController`.
  - `session-cache`: **SQL Server-backed IDistributedCache** to persist the `MachineName`, `SessionStartTime` and `DemoItem` behaviors written in `Global.asax.cs` and `AspNetSessionController`.
  - `aspnet-cutover`: **Side-by-side ASP.NET Core host with routed cutover**, so a new ASP.NET Core project comes online while the System.Web app stays deployable for rollback.
  - `brand-export-format`: **System.Text.Json** payloads over the existing Web API endpoint, replacing `Serializing.cs` BinaryFormatter usage consumed by `Controllers/WebApi/FilesController`.
  - `plan-checkpoint`: **Proceed** with the decision spikes resolved.

## Wave outline

### Wave 1 – Modernize shared libraries and cross-platform services

**Scope:** `eShopLegacy.Common`, `eShopLegacy.Utilities`, solution-level build props/targets, shared configuration docs.

**Dependencies:** None.

**Goals:**
1. Convert both class libraries to SDK-style and multi-target `net472` + `net10.0` so they can keep serving the System.Web host while enabling the new ASP.NET Core project.
2. Replace `BinaryFormatter` helpers in `eShopLegacy.Common/Utilities/Serializing.cs` with System.Text.Json serialization that can feed the new brand-export contract without unsafe deserialization.
3. Introduce provider-agnostic abstractions for messaging, blob/file storage and distributed session so both hosts share one adapter surface; wire them to Azure Service Bus, Azure Blob Storage and SQL Server cache packages.
4. Refactor EF artifacts (Catalog entities, hi/lo generator, CSV/SQL seeders in `Models/Infrastructure`) so EF Core projections and additive schema scripts live in the libraries instead of inside the legacy Web Application Project.
5. Document configuration expectations (connection strings, `UseMockData`, `UseCustomizationData`, backing-service secrets) under `.github/upgrades/.../by-task/...`.

### Wave 2 – Build the ASP.NET Core host and EF Core pipeline

**Scope:** New ASP.NET Core project (working name `eShopLegacyMVC.Core`), existing `eShopLegacyMVC` assets (controllers, views, filters, Bundles), catalog seeding scripts, application configuration.

**Dependencies:** Wave 1 (shared abstractions and SDK libraries).

**Goals:**
1. Scaffold the new ASP.NET Core MVC app targeting `net10.0`, copy the legacy controllers/views/filters, and re-implement Autofac/OWIN startup via ASP.NET Core hosting + DI while keeping the legacy project (`eShopLegacyMVC.Legacy`) deployable until cutover.
2. Port EF6 DbContext/initializers (`Models/CatalogDBContext`, `CatalogDBInitializer`) to EF Core, preserving hi/lo IDs, CSV-based seeding, and the UseCustomizationData/UseMockData flags.
3. Implement Azure Service Bus publishing for the “New catalog item” flow inside the ASP.NET Core controller, maintaining the label/payload semantics.
4. Move Pictures/Documents flows to Azure Blob Storage while preserving basename/overwrite behavior previously enforced through `FileService` impersonation and `PicController`.
5. Configure SQL Server-backed `IDistributedCache` + session middleware so `AspNetSessionController` still persists `DemoItem`, `MachineName`, and `SessionStartTime`, and ensure configuration works on Windows/Linux.
6. Replace the Web API BinaryFormatter endpoint with the agreed System.Text.Json payload, including a consumer-facing schema/version contract.
7. Add appsettings, connection-string and credential documentation for containerized/local deployments, plus additive schema migration procedures.

### Wave 3 – Test modernization, reconciliation, and cleanup

**Scope:** `eShopLegacyMVC.Test`, root solution (`eShopLegacyMVC.sln`), remaining legacy build artifacts (binding redirects, packages.config), feature flags/stubs introduced earlier.

**Dependencies:** Waves 1 and 2.

**Goals:**
1. Convert the MSTest project to SDK-style `net10.0`, update mocks to the ASP.NET Core abstractions, and remove direct System.Web references so `dotnet test` runs cross-platform.
2. Remove residual packages.config files, manual binding redirects, and System.Web-only helpers in Utilities/Common now that both hosts use the shared abstractions.
3. Add regression tests for Azure Service Bus publishing, blob document flows, SQL session persistence, and the System.Text.Json brand export.
4. Document any temporary toggles/stubs introduced during Waves 1–2 and close them out (except retiring the legacy host, which remains out of scope).

## Final validation stage

- Depends on every wave and reruns `dotnet build eShopLegacyMVC.sln` and `dotnet test eShopLegacyMVC.sln --logger trx --results-directory {results}` on Windows and Linux.
- Exercises catalog CRUD/pagination, picture/doc upload/download, session persistence across multiple hosts, brand export, database initialization on fresh and populated data, and Azure resource connectivity using the documented configuration.
- Produces the final verification document under `.github/upgrades/scenarios/dotnet-version-upgrade/` summarizing the destination, scope, exceptions and test evidence.

## Traceability

- Assessment ID: `assessment_01M9SPKM81QGN6Y0514NQPM8XJ`
- Interview artifacts: `msmq-replacement`, `storage-provider`, `session-cache`, `aspnet-cutover`, `brand-export-format`, `plan-checkpoint`
- Upstream artifacts reused by every wave: InvestigationReport `art_01M9SP922EZ789JV8YTV3239RB`, Spec `art_01M9SPB96H796KHS1BMFQXCQEK`, assessment synthesis `art_01M9SPZZ0C1GBXNCBJZV0CHAGC`
