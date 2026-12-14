# abpiskunov/eShopUpgrade-e2e – .NET 10 assessment

**Assessment ID:** `assessment_01M9SF1SWEDBWP8KB1K24TWBNP`  
**Commit scanned:** `40c861d` (main) via `assess_dotnet_projects` targeting `net10.0`  
**Picked projects (4):** `eShopLegacyMVC`, `eShopLegacyMVC.Test`, `eShopLegacy.Common`, `eShopLegacy.Utilities`  
**Resolved outside-picked list:** _none – graph enumeration found no additional projects._  
**Coverage:** All four projects published as nodes with dependency edges (graph revision `27:sha256:e8d236f...`). Code analysis for `eShopLegacyMVC` and `eShopLegacyMVC.Test` is marked **partial** because the shared environment lacks the .NET Framework 4.7.2 reference assemblies; the same limitation affects downstream scans until that targeting pack is installed. Manual inspection of the affected projects confirmed the System.Web- and System.Messaging-based code paths described below, so no further projects or references are unaccounted for.

## Compatibility findings
1. **Legacy ASP.NET MVC 5 + Web API host (Project.0001/0002, NuGet.0001/0003, Feature.0001/1000).** `eShopLegacyMVC` is a classic WAP targeting `net472`, relying on Global.asax, `System.Web.Mvc`, `System.Web.Http`, IIS modules, `System.Web.Optimization` bundling, and OWIN Startup (`Startup.Auth.cs`). None of those assemblies build on .NET 10. Converting the project to SDK style and retargeting requires a full ASP.NET Core rewrite of routing, filters, dependency injection, authentication and static-file handling.
2. **System.Web dependencies in shared libraries/tests (Api.0002, Binding.0003/0004/0006/0007).** `eShopLegacy.Utilities` embeds direct `System.Web` helpers and is referenced by both the site and tests. `eShopLegacyMVC.Test` references `System.Web.*` assemblies and inherits MVC bindingRedirects; MSTest output applies binding redirects that will disappear once the test project becomes SDK style. Session-based controllers (`AspNetSessionController`) and HttpContext-bound helpers must be reworked to ASP.NET Core abstractions.
3. **Messaging and session infrastructure (Feature.0001, NuGet.0001).** `CatalogController.QueueItemCreatedMessage` pushes new catalog items into an MSMQ queue using `System.Messaging` with a queue path from `appSettings:NewItemQueuePath`. MSMQ and the `Microsoft.AspNet.SessionState.SessionStateModule` registered in Web.config are unsupported on .NET 10. Planning must decide between Azure Service Bus, Storage queues, or another queue provider, and how to persist session state (distributed cache vs. removing the sample feature).
4. **Data layer is Entity Framework 6 (Api.0001/0002, NuGet.0002/0005).** `eShopLegacy.Common` and `eShopLegacyMVC` share EF6 DbContext types and migrations. EF6 only targets .NET Framework; porting to .NET 10 requires refactoring to EF Core (or replacing with Dapper/service calls) plus rewriting identity’s `ApplicationDbContext`. Until the choice is made, those contexts block retargeting.
5. **File/document handling is Windows-only.** `FileService` impersonates Windows accounts via `advapi32.dll::LogonUser`, reaches a UNC share configured through `files:*` appSettings, and streams uploads/downloads through `HttpFileCollectionBase`. This must be replaced with cross-platform storage (Azure Files/Blob or equivalent) plus managed impersonation/secret storage before running on .NET 10 containers.
6. **Authentication and external services.** ASP.NET Identity 2.2.3, CookieAuthentication and Application Insights web modules are all incompatible packages. `ApplicationUser.ZipCode` calls an on-prem WCF-style endpoint (`http://10.0.0.42/UserLookup.svc/zipCode`) synchronously, requiring an HTTP client abstraction and resiliency when moving to ASP.NET Core.
7. **Client-side packages with vulnerabilities.** The scan flagged outdated `jQuery (3.3.1)`, `jQuery.Validation (1.17.0)` and `Newtonsoft.Json (12.0.1)` plus deprecated Web optimization bits. These must be upgraded or reimplemented and bundled via ASP.NET Core static-file middleware/build tooling.
8. **Build system modernization.** Every project uses `packages.config`, hard-coded HintPaths and manual binding redirects. Converting to SDK style with `PackageReference`, `Directory.Build.props/targets`, and removing manual binding redirects is a prerequisite for dotnet build/test, CI and ultimately multi-targeting.

## External prerequisites to preserve
- SQL connection strings point to LocalDB instances (`CatalogDBContext`, `IdentityDBContext`); hosting on Linux or containers will require Azure SQL/SQL Server equivalents and secret management.
- File uploads depend on the `files:BasePath` UNC share plus service-account credentials.
- MSMQ queue `NewItemQueuePath` must be recreated or replaced.
- Application Insights instrumentation key and telemetry modules must be migrated to the latest AspNetCore SDK.

## Proposed migration outline
1. **Bootstrap ASP.NET Core host (Wave 1).** Stand up a new ASP.NET Core MVC project targeting `net10.0`, move shared view models, Razor views and controllers incrementally, and replace System.Web.Optimization with bundler/build steps. Adopt built-in DI (or Autofac.Core) instead of MVC5 integration packages, and port OWIN Startup/Auth to ASP.NET Core Identity/Cookie middleware.
2. **Modernize data and identity (Wave 2).** Choose EF Core (recommended for parity) and migrate `CatalogDBContext`/`ApplicationDbContext` plus migrations/tests. Validate SQL schema compatibility and ensure seeding patterns remain. If EF Core is not viable, isolate EF6 behind service endpoints before retargeting.
3. **Replace messaging, session and file services (Wave 3).** Introduce an asynchronous queue abstraction (Azure Service Bus/Storage Queue) and implement background processing. Swap `HttpContext.Session` with IDistributedCache-backed session or remove the demo. Replace `FileService` with cloud storage + Azure AD/service principal auth.
4. **Clients/tests and hardening (Wave 4).** Port MSTest projects to SDK style on `net10.0`, update test doubles, and remove System.Web dependencies. Upgrade client packages (jQuery, bootstrap) and consolidate configuration into `appsettings`. Re-run assessment on the upgraded tree to ensure no lingering Framework-only packages remain.

## Open decisions to carry into upgrade planning
- **Hosting shape:** Single ASP.NET Core MVC application vs. splitting API/UI or adopting Razor Components. Evidence: MVC5 + Web API 2 combined in `eShopLegacyMVC`.
- **Data persistence:** EF Core migration vs. alternate data stack; EF6 is incompatible with .NET 10.
- **Messaging/session replacement:** MSMQ queue path & ASP.NET Session module require new infrastructure; candidates include Azure Service Bus and distributed cache.
- **Windows-specific IO:** UNC-based FileService, Windows impersonation and LocalDB usage need cross-platform replacements.

## Validation references
- Build: `dotnet build eShopLegacyMVC.sln -c Release`
- Test: `dotnet test eShopLegacyMVC.sln -c Release --logger trx --results-directory {results}` (rerun filter supported as noted in the investigation report)

Re-run the assessment after the environment installs the .NET Framework 4.7.2 reference assemblies so code-based rules can analyze the MVC host and tests without limitations; until then the findings above reflect manual review plus the available structural scan data.
