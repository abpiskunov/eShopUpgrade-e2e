# eShopLegacyMVC upgrade investigation (Dec 2026)

## Target and scope

- **Destination:** net10.0 (current GA release) per work-item intent; no conflicting pins (`global.json` absent).
- **In-scope solution:** `eShopLegacyMVC.sln` (4 projects). All remain on .NET Framework (two `net461` libraries, two `net472` projects) with `packages.config` + classic MSBuild imports; no Directory.Build.* ownership to reconcile.

## Project inventory

| Project | Target | Role | Key notes |
| --- | --- | --- | --- |
| `eShopLegacy.Common/eShopLegacy.Common.csproj` | net461 | Shared data/model library | Entity Framework 6.0 via `packages.config`; ships serializer utilities and view models; no ASP.NET dependencies yet. |
| `eShopLegacy.Utilities/eShopLegacy.Utilities.csproj` | net461 | Helper library | References `System.Web` helpers; no NuGet packages; depends on `eShopLegacy.Common`. |
| `eShopLegacyMVC/eShopLegacyMVC.csproj` | net472 | ASP.NET MVC 5 web app | Heavy `System.Web` surface (MVC 5.2.7, Web API 2.2, OWIN 4.2.2, WebGrease, bundling/minification, Application Insights, Microsoft.AspNet.Identity 2, Autofac, System.Messaging). Includes TypeScript/MSBuild compiler props. |
| `eShopLegacyMVC.Test/eShopLegacyMVC.Test.csproj` | net472 | MSTest unit tests | MSTest V2 with Moq/Castle.Core; loads MVC/Web API assemblies and the web project directly. |

## Observations & upgrade risks

- **System.Web stack:** The MVC host, filters, bundling, HttpModules, Web API controllers, and WebForms-based SessionState module are all tied to classic ASP.NET. Porting to .NET 10 requires adopting ASP.NET Core MVC + middleware equivalents, reworking `Global.asax`, and replacing `App_Start` config patterns (Autofac registrations, Identity setup, Web API routes, bundle config).
- **Entity Framework 6:** EF6 targets .NET Framework only. Both the MVC project and `eShopLegacy.Common` depend on it, so the data layer must migrate to EF Core (plus rework EDM configuration, migrations, SQL initialization) before net10.0 retargeting.
- **System.Messaging / MSMQ:** Referenced by the MVC app and tests; there is no in-box MSMQ client for .NET 10, so either remove the dependency or replace it (e.g., Azure Service Bus, RabbitMQ, or a custom abstraction).
- **Application Insights classic SDK & diagnostics packages** (`Microsoft.ApplicationInsights.*`, `Microsoft.Diagnostics.DiagnosticSource`, etc.) are pinned to net45/net46 builds; replacements exist for ASP.NET Core but require new packages and startup wiring.
- **Tooling-era imports:** `Microsoft.Net.Compilers` and `Microsoft.CodeDom.Providers.DotNetCompilerPlatform` packages front-load Roslyn/CodeDOM. These are unnecessary once on SDK-style projects and can be removed, but they complicate the interim migration.
- **Test surface coupling:** Tests link directly against MVC controllers and rely on System.Web types. They must be updated alongside the ASP.NET Core port or use adapter shims because ASP.NET Core controllers and dependency injection patterns differ.

## Assessment sizing & next actions

- `studio-get_project_graph` groups every project into a single cluster (`c01`), and no prior assessment coverage exists.
- **Recommended assessment node:** one scan Task covering all four project paths (cluster c01). Its output will feed the upgrade-planning stage before any delivery work begins.
- Pending that scan, capture: EF-to-EF Core migration scope, the ASP.NET Core port plan (including identity/auth, bundling, file services, MSMQ replacement), and the MSTest strategy on net10.0.
