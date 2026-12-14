# eShopLegacyMVC\eShopLegacyMVC.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net472
- **Proposed Target Framework:** net10.0
- **SDK-style**: False
- **Project Kind:** Wap
- **Dependencies**: 2
- **Dependants**: 1
- **Number of Files**: 154
- **Number of Files with Incidents**: 31
- **Lines of Code**: 2853
- **Estimated LOC to modify**: 463+ (at least 16.2% of the project)

## Related Projects

**Depends on (2)** — projects this one references:

- [D:\w\zdy5qcebh3\sb\19gm0zpseypg\abpiskunov-eShopUpgrade-e2e\eShopLegacy.Common\eShopLegacy.Common.csproj](../projects/eShopLegacy.Common.md)
- [D:\w\zdy5qcebh3\sb\19gm0zpseypg\abpiskunov-eShopUpgrade-e2e\eShopLegacy.Utilities\eShopLegacy.Utilities.csproj](../projects/eShopLegacy.Utilities.md)

**Depended on by (1)** — projects that reference this one:

- [D:\w\zdy5qcebh3\sb\19gm0zpseypg\abpiskunov-eShopUpgrade-e2e\eShopLegacyMVC.Test\eShopLegacyMVC.Test.csproj](../projects/eShopLegacyMVC.Test.md)

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 384 | High - Require code changes |
| 🟡 Source Incompatible | 77 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 2 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 1736 |  |
| ***Total APIs Analyzed*** | ***2199*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| Antlr | 3.5.0.2 | Replace with new package Antlr4=4.6.6 | 🟡 Potential | NuGet package upgrade is recommended |
| Autofac.Mvc5 | 4.0.2 | — | 🔴 Mandatory | NuGet package is incompatible |
| Autofac.WebApi2 | 4.3.1 | — | 🔴 Mandatory | NuGet package is incompatible |
| EntityFramework | 6.2.0 | 6.5.2 | 🟡 Potential | NuGet package upgrade is recommended |
| EntityFramework | 6.2.0 | — | 🔵 Optional | NuGet package is deprecated |
| jQuery | 3.3.1 | 3.5.0 | 🔵 Optional | NuGet package contains security vulnerability. Lowest version with no known vulnerabilities; the newest version is 3.7.1. |
| jQuery.Validation | 1.17.0 | 1.21.0 | 🔵 Optional | NuGet package contains security vulnerability |
| Microsoft.ApplicationInsights | 2.9.1 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.ApplicationInsights.Agent.Intercept | 2.4.0 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.ApplicationInsights.DependencyCollector | 2.9.0 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.ApplicationInsights.PerfCounterCollector | 2.9.0 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.ApplicationInsights.Web | 2.9.0 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.ApplicationInsights.Web | 2.9.0 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.ApplicationInsights.WindowsServer | 2.9.0 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.ApplicationInsights.WindowsServer.TelemetryChannel | 2.9.1 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.AspNet.Identity.Core | 2.2.3 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.AspNet.Identity.EntityFramework | 2.2.3 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.AspNet.Identity.Owin | 2.2.3 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.AspNet.Identity.Owin | 2.2.3 | — | 🔵 Optional | NuGet package contains security vulnerability |
| Microsoft.AspNet.Mvc | 5.2.7 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.AspNet.Razor | 3.2.7 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.AspNet.SessionState.SessionStateModule | 1.1.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.AspNet.TelemetryCorrelation | 1.0.5 | 1.0.3 | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.AspNet.Web.Optimization | 1.1.3 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.AspNet.Web.Optimization | 1.1.3 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.AspNet.WebApi.Core | 5.2.7 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.AspNet.WebApi.WebHost | 5.2.7 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.AspNet.WebPages | 3.2.7 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.Bcl.AsyncInterfaces | 1.1.0 | 10.0.16 | 🟡 Potential | NuGet package upgrade is recommended |
| Microsoft.CodeDom.Providers.DotNetCompilerPlatform | 2.0.1 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.jQuery.Unobtrusive.Validation | 3.2.11 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.Net.Compilers | 4.2.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.Net.Compilers | 4.2.0 | — | 🔵 Optional | NuGet package is deprecated |
| Microsoft.Owin | 4.2.2 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.Owin.Host.SystemWeb | 4.2.2 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.Owin.Security | 4.2.2 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.Owin.Security.Cookies | 4.2.2 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.Owin.Security.OAuth | 3.0.1 | — | 🔴 Mandatory | NuGet package is incompatible |
| Microsoft.Owin.Security.OAuth | 3.0.1 | Replace with new package Microsoft.AspNetCore.Authentication.JwtBearer=10.0.16 | 🔵 Optional | NuGet package is deprecated |
| Microsoft.Web.Infrastructure | 1.0.0.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Newtonsoft.Json | 12.0.1 | 13.0.1 | 🟡 Potential | NuGet package upgrade is recommended. Lowest version with no known vulnerabilities; the newest version is 13.0.4. |
| Newtonsoft.Json | 12.0.1 | 13.0.1 | 🔵 Optional | NuGet package contains security vulnerability. Lowest version with no known vulnerabilities; the newest version is 13.0.4. |
| Owin | 1.0 | — | 🔴 Mandatory | NuGet package is incompatible |
| System.Buffers | 4.5.1 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| System.Diagnostics.DiagnosticSource | 4.7.1 | 10.0.16 | 🟡 Potential | NuGet package upgrade is recommended |
| System.Diagnostics.PerformanceCounter | 4.5.0 | 10.0.16 | 🟡 Potential | NuGet package upgrade is recommended |
| System.IO.Compression | 4.3.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| System.IO.Compression.ZipFile | 4.3.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| System.IO.Pipelines | 4.5.1 | 10.0.16 | 🟡 Potential | NuGet package upgrade is recommended |
| System.Memory | 4.5.4 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| System.Numerics.Vectors | 4.5.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| System.Runtime.CompilerServices.Unsafe | 4.5.3 | 6.1.2 | 🟡 Potential | NuGet package upgrade is recommended |
| System.Threading.Channels | 4.5.0 | 10.0.16 | 🟡 Potential | NuGet package upgrade is recommended |
| System.Threading.Tasks.Extensions | 4.5.2 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

## Binding Redirect Configuration

| Rule | Severity | Details | Recommendation |
| :--- | :---: | :--- | :--- |
| Manual redirect conflicts with auto-generated version | 🔴 Mandatory | Manual redirect for Newtonsoft.Json targets 12.0.0.0 but auto-generation would target 12.0.1 (MSB3836 conflict) | An explicit binding redirect targets a different version than what auto-generation would produce. MSBuild will throw MSB3836 conflict error because it cannot determine which redirect wins. |
| Manual redirect conflicts with auto-generated version | 🔴 Mandatory | Manual redirect for WebGrease targets 1.6.5135.21930 but auto-generation would target 1.6.0 (MSB3836 conflict) | An explicit binding redirect targets a different version than what auto-generation would produce. MSBuild will throw MSB3836 conflict error because it cannot determine which redirect wins. |
| Manual redirect conflicts with auto-generated version | 🔴 Mandatory | Manual redirect for System.Diagnostics.DiagnosticSource targets 4.0.5.0 but auto-generation would target 4.7.1 (MSB3836 conflict) | An explicit binding redirect targets a different version than what auto-generation would produce. MSBuild will throw MSB3836 conflict error because it cannot determine which redirect wins. |
| Manual redirect conflicts with auto-generated version | 🔴 Mandatory | Manual redirect for System.Memory targets 4.0.1.1 but auto-generation would target 4.5.4 (MSB3836 conflict) | An explicit binding redirect targets a different version than what auto-generation would produce. MSBuild will throw MSB3836 conflict error because it cannot determine which redirect wins. |
| Manual redirect conflicts with auto-generated version | 🔴 Mandatory | Manual redirect for System.Buffers targets 4.0.3.0 but auto-generation would target 4.5.1 (MSB3836 conflict) | An explicit binding redirect targets a different version than what auto-generation would produce. MSBuild will throw MSB3836 conflict error because it cannot determine which redirect wins. |
| Binding redirect forces version downgrade | 🟡 Potential | Binding redirect for Newtonsoft.Json targets 12.0.0.0 but package provides 12.0.1 | A binding redirect's newVersion is lower than the version provided by the NuGet package. This forced downgrade usually causes a load failure at runtime because the expected assembly version is not available. |
| Binding redirect forces version downgrade | 🟡 Potential | Binding redirect for System.Buffers targets 4.0.3.0 but package provides 4.5.1 | A binding redirect's newVersion is lower than the version provided by the NuGet package. This forced downgrade usually causes a load failure at runtime because the expected assembly version is not available. |
| Binding redirect forces version downgrade | 🟡 Potential | Binding redirect for System.Diagnostics.DiagnosticSource targets 4.0.5.0 but package provides 4.7.1 | A binding redirect's newVersion is lower than the version provided by the NuGet package. This forced downgrade usually causes a load failure at runtime because the expected assembly version is not available. |
| Binding redirect forces version downgrade | 🟡 Potential | Binding redirect for System.Memory targets 4.0.1.1 but package provides 4.5.4 | A binding redirect's newVersion is lower than the version provided by the NuGet package. This forced downgrade usually causes a load failure at runtime because the expected assembly version is not available. |

## Project Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |
| MSMQ & Message Queuing | 11 | 2.4% | Microsoft Message Queue (MSMQ) APIs for Windows-based message queuing that are not supported in .NET Core/.NET. MSMQ is a Windows-specific technology. Migrate to RabbitMQ, Azure Service Bus, or other modern message queues. |
| Legacy Configuration System | 18 | 3.9% | Legacy XML-based configuration system (app.config/web.config) that has been replaced by a more flexible configuration model in .NET Core. The old system was rigid and XML-based. Migrate to Microsoft.Extensions.Configuration with JSON/environment variables; use System.Configuration.ConfigurationManager NuGet package as interim bridge if needed. |
| ASP.NET Framework (System.Web) | 385 | 83.2% | Legacy ASP.NET Framework APIs for web applications (System.Web.*) that don't exist in ASP.NET Core due to architectural differences. ASP.NET Core represents a complete redesign of the web framework. Migrate to ASP.NET Core equivalents or consider System.Web.Adapters package for compatibility. |

