# eShopLegacyMVC .NET 10 upgrade — investigation

**Date:** 2026-12-08  
**Task:** tsk_01M9BNH96A3T72CQEMEZAY8S62

## Target and scope

- Requested destination: **.NET 10 (net10.0)**; treat as the approved target for every project in this solution.
- In scope: the full `eShopLegacyMVC.sln` set — `eShopLegacyMVC`, `eShopLegacyMVC.Test`, `eShopLegacy.Common`, `eShopLegacy.Utilities`.

## Current project inventory

| Project | Declared TFM | Key observations |
| --- | --- | --- |
| `eShopLegacyMVC/eShopLegacyMVC.csproj` | `v4.7.2` | ASP.NET MVC 5 + Web API 2 site (`ProjectTypeGuids` include `{349c5851-65df-11da-9384-00065b846f21}`) with `packages.config`, TypeScript tooling, Global.asax, OWIN startup, Application Insights, Autofac, EF6. |
| `eShopLegacyMVC.Test/eShopLegacyMVC.Test.csproj` | `v4.7.2` | MSTest V1 project (TeamTest targets) referencing ASP.NET MVC runtime assemblies and the web project. |
| `eShopLegacy.Common/eShopLegacy.Common.csproj` | `v4.6.1` | Class library for catalog models with EF6 (`EntityFramework` 6.0.0). |
| `eShopLegacy.Utilities/eShopLegacy.Utilities.csproj` | `v4.6.1` | Utility library referencing System.Web helpers. |

Every project is legacy, non-SDK style and uses `packages.config`.

## Compatibility considerations

- **System.Web stack:** The web app references MVC 5.2.7, Web API, OWIN on System.Web, Microsoft.AspNet.Identity 2.x, WebGrease, bundling/minification components, and Global.asax handlers. None run on .NET 10; the app must migrate to ASP.NET Core equivalents (Startup, middleware, Identity, dependency injection, static file hosting, bundling).
- **Entity Framework 6:** All projects share EF6 packages (`EntityFramework` 6.0/6.2). EF6 classic does not run on .NET 10; plan either EF Core port or EF6 compatibility shim (unlikely). Database initialization logic (CatalogDBInitializer) must be reimplemented.
- **Infrastructure tooling:** Microsoft.Net.Compilers, Microsoft.CodeDom.Providers, and TypeScript MSBuild targets are tied to the legacy build; ASP.NET Core uses the SDK-built Razor pipeline and modern bundlers. Microsoft.ApplicationInsights.* Web packages depend on System.Web; need new ASP.NET Core telemetry packages.
- **Tests:** `eShopLegacyMVC.Test` is an MSTest desktop project referencing System.Web and MVC runtime assemblies. Tests will need to convert to SDK-style `net10.0` (or multi-target) and replace direct MVC dependencies with ASP.NET Core test abstractions.
- **System.Messaging and other Windows-only APIs:** The MVC project references `System.Messaging` and `System.Runtime.Caching`; replacements or feature changes are required because .NET 10 (cross-platform CoreCLR) does not ship MSMQ or the legacy caching APIs.

## Assessment sizing & coverage

- No prior assessment artifacts or pinned coverage for this repository.
- `get_project_graph` reports **4 projects** in a single cluster (c01). This is within the single-scan limit (≤25 projects).
- Recommended assessment shape: **one scan task** covering all four projects (the entire solution) followed by the scenario-mandated upgrade-planning stage.

## Proposed next action

1. Dispatch a scan task bound to this work item that runs `dotnet-tools-assess_dotnet_projects` on `eShopLegacyMVC.sln` (or the repository root) targeting `net10.0`. Its findings will drive the upgrade plan.
2. After the scan completes, unblock the upgrade planning stage to interview on ASP.NET Core port strategy, EF migration path, and test approach.

Document owner: investigating phase of work item `tsk_01M9BNH96A3T72CQEMEZAY8S62`.
