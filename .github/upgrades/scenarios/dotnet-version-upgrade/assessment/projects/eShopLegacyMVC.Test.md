# eShopLegacyMVC.Test\eShopLegacyMVC.Test.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net472
- **Proposed Target Framework:** net10.0
- **SDK-style**: False
- **Project Kind:** ClassicClassLibrary
- **Dependencies**: 2
- **Dependants**: 0
- **Number of Files**: 7
- **Number of Files with Incidents**: 5
- **Lines of Code**: 765
- **Estimated LOC to modify**: 67+ (at least 8.8% of the project)

## Related Projects

**Depends on (2)** — projects this one references:

- [D:\w\zdy5qcebh3\sb\f65aye23v2pv\abpiskunov-eShopUpgrade-e2e\eShopLegacy.Common\eShopLegacy.Common.csproj](../projects/eShopLegacy.Common.md)
- [D:\w\zdy5qcebh3\sb\f65aye23v2pv\abpiskunov-eShopUpgrade-e2e\eShopLegacyMVC\eShopLegacyMVC.csproj](../projects/eShopLegacyMVC.md)

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 42 | High - Require code changes |
| 🟡 Source Incompatible | 25 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 716 |  |
| ***Total APIs Analyzed*** | ***783*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| Microsoft.AspNet.Mvc | 5.2.7 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.AspNet.Razor | 3.2.7 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.AspNet.WebPages | 3.2.7 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.Web.Infrastructure | 1.0.0.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| MSTest.TestAdapter | 2.2.10 | — | 🔵 Optional | NuGet package is deprecated |
| MSTest.TestFramework | 2.2.10 | — | 🔵 Optional | NuGet package is deprecated |
| System.Runtime.CompilerServices.Unsafe | 4.5.3 | 6.1.2 | 🟡 Potential | NuGet package upgrade is recommended |
| System.Threading.Tasks.Extensions | 4.5.4 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

## Binding Redirect Configuration

| Rule | Severity | Details | Recommendation |
| :--- | :---: | :--- | :--- |
| Manual redirect conflicts with auto-generated version | 🔴 Mandatory | Manual redirect for System.Threading.Tasks.Extensions targets 4.2.0.0 but auto-generation would target 4.5.4 (MSB3836 conflict) | An explicit binding redirect targets a different version than what auto-generation would produce. MSBuild will throw MSB3836 conflict error because it cannot determine which redirect wins. |
| Library-hosted entry point missing GenerateBindingRedirectsOutputType | 🟡 Potential | OutputType=Library with test framework references, GenerateBindingRedirectsOutputType not set | Project outputs a library but may host entry points (e.g., unit tests, plugins). GenerateBindingRedirectsOutputType is not set. MSBuild only generates config files for Exe output types by default — without this flag, the test runner or plugin host will look for a config file that does not exist, causing hard-to-debug failures. |
| Binding redirect forces version downgrade | 🟡 Potential | Binding redirect for System.Threading.Tasks.Extensions targets 4.2.0.0 but package provides 4.5.4 | A binding redirect's newVersion is lower than the version provided by the NuGet package. This forced downgrade usually causes a load failure at runtime because the expected assembly version is not available. |

## Project Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |
| ASP.NET Framework (System.Web) | 67 | 100.0% | Legacy ASP.NET Framework APIs for web applications (System.Web.*) that don't exist in ASP.NET Core due to architectural differences. ASP.NET Core represents a complete redesign of the web framework. Migrate to ASP.NET Core equivalents or consider System.Web.Adapters package for compatibility. |

