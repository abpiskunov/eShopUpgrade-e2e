# eShopLegacy.Common\eShopLegacy.Common.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net461
- **Proposed Target Framework:** net10.0
- **SDK-style**: False
- **Project Kind:** ClassicClassLibrary
- **Dependencies**: 0
- **Dependants**: 3
- **Number of Files**: 7
- **Number of Files with Incidents**: 2
- **Lines of Code**: 190
- **Estimated LOC to modify**: 3+ (at least 1.6% of the project)

## Related Projects

**Depended on by (3)** — projects that reference this one:

- [D:\w\0fe0cp2rzw\sb\4c2q2e40fpvh\abpiskunov-eShopUpgrade-e2e\eShopLegacy.Utilities\eShopLegacy.Utilities.csproj](../projects/eShopLegacy.Utilities.md)
- [D:\w\0fe0cp2rzw\sb\4c2q2e40fpvh\abpiskunov-eShopUpgrade-e2e\eShopLegacyMVC.Test\eShopLegacyMVC.Test.csproj](../projects/eShopLegacyMVC.Test.md)
- [D:\w\0fe0cp2rzw\sb\4c2q2e40fpvh\abpiskunov-eShopUpgrade-e2e\eShopLegacyMVC\eShopLegacyMVC.csproj](../projects/eShopLegacyMVC.md)

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 1 | High - Require code changes |
| 🟡 Source Incompatible | 2 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 193 |  |
| ***Total APIs Analyzed*** | ***196*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| EntityFramework | 6.0.0 | 6.5.2 | 🟡 Potential | NuGet package upgrade is recommended |
| EntityFramework | 6.0.0 | — | 🔵 Optional | NuGet package is deprecated |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

## Binding Redirect Configuration

| Rule | Severity | Details | Recommendation |
| :--- | :---: | :--- | :--- |
| AutoGenerateBindingRedirects not set and no manual redirects | 🟡 Potential | AutoGenerateBindingRedirects is not set in eShopLegacy.Common.csproj, no manual redirects found | AutoGenerateBindingRedirects is not set and no manual binding redirects were found. In some project types the default is false, leading to unpredictable behavior across different build environments or developer machines. |

## Project Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |
| Deprecated Remoting & Serialization | 3 | 100.0% | Legacy .NET Remoting, BinaryFormatter, and related serialization APIs that are deprecated and removed for security reasons. Remoting provided distributed object communication but had significant security vulnerabilities. Migrate to gRPC, HTTP APIs, or modern serialization (System.Text.Json, protobuf). |

