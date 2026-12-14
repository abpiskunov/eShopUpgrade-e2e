# eShopLegacy.Utilities\eShopLegacy.Utilities.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net461
- **Proposed Target Framework:** net10.0
- **SDK-style**: False
- **Project Kind:** ClassicClassLibrary
- **Dependencies**: 1
- **Dependants**: 1
- **Number of Files**: 2
- **Number of Files with Incidents**: 2
- **Lines of Code**: 45
- **Estimated LOC to modify**: 6+ (at least 13.3% of the project)

## Related Projects

**Depends on (1)** — projects this one references:

- [D:\w\zdy5qcebh3\sb\19gm0zpseypg\abpiskunov-eShopUpgrade-e2e\eShopLegacy.Common\eShopLegacy.Common.csproj](../projects/eShopLegacy.Common.md)

**Depended on by (1)** — projects that reference this one:

- [D:\w\zdy5qcebh3\sb\19gm0zpseypg\abpiskunov-eShopUpgrade-e2e\eShopLegacyMVC\eShopLegacyMVC.csproj](../projects/eShopLegacyMVC.md)

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 6 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 3 |  |
| ***Total APIs Analyzed*** | ***9*** |  |

## Binding Redirect Configuration

| Rule | Severity | Details | Recommendation |
| :--- | :---: | :--- | :--- |
| AutoGenerateBindingRedirects not set and no manual redirects | 🟡 Potential | AutoGenerateBindingRedirects is not set in eShopLegacy.Utilities.csproj, no manual redirects found | AutoGenerateBindingRedirects is not set and no manual binding redirects were found. In some project types the default is false, leading to unpredictable behavior across different build environments or developer machines. |

## Project Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |
| ASP.NET Framework (System.Web) | 6 | 100.0% | Legacy ASP.NET Framework APIs for web applications (System.Web.*) that don't exist in ASP.NET Core due to architectural differences. ASP.NET Core represents a complete redesign of the web framework. Migrate to ASP.NET Core equivalents or consider System.Web.Adapters package for compatibility. |

