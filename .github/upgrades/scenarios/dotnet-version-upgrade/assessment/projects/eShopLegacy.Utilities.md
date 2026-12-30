# eShopLegacy.Utilities\eShopLegacy.Utilities.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net10.0
- **Proposed Target Framework:** net11.0
- **SDK-style**: True
- **Project Kind:** ClassLibrary
- **Dependencies**: 1
- **Dependants**: 4
- **Number of Files**: 11
- **Number of Files with Incidents**: 5
- **Lines of Code**: 504
- **Estimated LOC to modify**: 16+ (at least 3.2% of the project)

## Related Projects

**Depends on (1)** — projects this one references:

- [Q:\\.copilot_work\studio-tracks\sb\k\6bc9g4r571nz\abpiskunov-eShopUpgrade-e2e\eShopLegacy.Common\eShopLegacy.Common.csproj](../projects/eShopLegacy.Common.md)

**Depended on by (4)** — projects that reference this one:

- [Q:\\.copilot_work\studio-tracks\sb\k\6bc9g4r571nz\abpiskunov-eShopUpgrade-e2e\eShopLegacy.ProviderIntegrationTests\eShopLegacy.ProviderIntegrationTests.csproj](../projects/eShopLegacy.ProviderIntegrationTests.md)
- [Q:\\.copilot_work\studio-tracks\sb\k\6bc9g4r571nz\abpiskunov-eShopUpgrade-e2e\eShopLegacy.Shared.Tests\eShopLegacy.Shared.Tests.csproj](../projects/eShopLegacy.Shared.Tests.md)
- [Q:\\.copilot_work\studio-tracks\sb\k\6bc9g4r571nz\abpiskunov-eShopUpgrade-e2e\eShopLegacyMVC.Test\eShopLegacyMVC.Test.csproj](../projects/eShopLegacyMVC.Test.md)
- [Q:\\.copilot_work\studio-tracks\sb\k\6bc9g4r571nz\abpiskunov-eShopUpgrade-e2e\eShopLegacyMVC\eShopLegacyMVC.csproj](../projects/eShopLegacyMVC.md)

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 14 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 2 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 487 |  |
| ***Total APIs Analyzed*** | ***503*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| Microsoft.Extensions.Caching.Abstractions | 10.0.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |
| Microsoft.Extensions.Options | 10.0.0 | — | 🔴 Mandatory | NuGet package functionality is included with framework reference |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

