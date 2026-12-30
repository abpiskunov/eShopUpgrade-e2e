# Projects and dependencies analysis

This document provides a comprehensive overview of the projects and their dependencies in the context of upgrading to .NETCoreApp,Version=v11.0.

Detailed findings live alongside this file in `assessment/`. This page is the index: read it first, then open only the documents you need.

## Table of Contents

- [Executive Summary](#executive-summary)
  - [Highlevel Metrics](#highlevel-metrics)
  - [Projects Compatibility](#projects-compatibility)
  - [Package Compatibility](#package-compatibility)
  - [API Compatibility](#api-compatibility)
- [Top API Migration Challenges](#top-api-migration-challenges)
  - [Technologies and Features](#technologies-and-features)
  - [Most Frequent API Issues](#most-frequent-api-issues)
- [Detailed Reports](#detailed-reports)
  - [Aggregate NuGet packages details](assessment/nuget/aggregate-packages.md)
  - [Most Frequent API Issues (complete list)](assessment/api-issues/most-frequent-api-issues.md)
  - [Project Details](#project-details)

## Executive Summary

### Highlevel Metrics

| Metric | Count | Status |
| :--- | :---: | :--- |
| Total Projects | 7 | All require upgrade |
| Total NuGet Packages | 105 | All compatible |
| Total Code Files | 191 |  |
| Total Code Files with Incidents | 54 |  |
| Total Lines of Code | 16444 |  |
| Total Number of Issues | 208 |  |
| Proposed Target Framework | net11.0 |  |
| Estimated LOC to modify | 192+ | at least 1.2% of codebase |

### Projects Compatibility

| Project | Target Framework | Difficulty | Test Coverage | Package Issues | API Issues | Binding Issues | Est. LOC Impact | Description |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| [eShopLegacy.Common\eShopLegacy.Common.csproj](assessment/projects/eShopLegacy.Common.md) | net10.0 | 🟢 Low | 🧪 Recommended | 0 | 6 | 0 | 6+ | ClassLibrary, Sdk Style = True |
| [eShopLegacy.ProviderIntegrationTests\eShopLegacy.ProviderIntegrationTests.csproj](assessment/projects/eShopLegacy.ProviderIntegrationTests.md) | net10.0 | 🟢 Low | — | 0 | 5 | 0 | 5+ | DotNetCoreApp, Sdk Style = True |
| [eShopLegacy.Shared.Tests\eShopLegacy.Shared.Tests.csproj](assessment/projects/eShopLegacy.Shared.Tests.md) | net10.0 | 🟢 Low | — | 0 | 33 | 0 | 33+ | DotNetCoreApp, Sdk Style = True |
| [eShopLegacy.Utilities\eShopLegacy.Utilities.csproj](assessment/projects/eShopLegacy.Utilities.md) | net10.0 | 🟢 Low | 🧪 Recommended | 2 | 16 | 0 | 16+ | ClassLibrary, Sdk Style = True |
| [eShopLegacyMVC.Host.Tests\eShopLegacyMVC.Host.Tests.csproj](assessment/projects/eShopLegacyMVC.Host.Tests.md) | net10.0 | 🟢 Low | — | 0 | 90 | 0 | 90+ | DotNetCoreApp, Sdk Style = True |
| [eShopLegacyMVC.Test\eShopLegacyMVC.Test.csproj](assessment/projects/eShopLegacyMVC.Test.md) | net10.0 | 🟢 Low | — | 0 | 9 | 0 | 9+ | DotNetCoreApp, Sdk Style = True |
| [eShopLegacyMVC\eShopLegacyMVC.csproj](assessment/projects/eShopLegacyMVC.md) | net10.0 | 🟢 Low | 🧪 Recommended | 0 | 33 | 0 | 33+ | AspNetCore, Sdk Style = True |

🧪 **Test Coverage** — projects risky enough to add behavior-locking tests before upgrading, to catch regressions the upgrade may introduce. Requires the **dotnet-test** plugin.

### Package Compatibility

| Status | Count | Percentage |
| :--- | :---: | :---: |
| ✅ Compatible | 105 | 100.0% |
| ⚠️ Incompatible | 0 | 0.0% |
| 🔄 Upgrade Recommended | 0 | 0.0% |
| ***Total NuGet Packages*** | ***105*** | ***100%*** |

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 22 | High - Require code changes |
| 🟡 Source Incompatible | 40 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 130 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 20834 |  |
| ***Total APIs Analyzed*** | ***21026*** |  |

## Top API Migration Challenges

### Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |

### Most Frequent API Issues

| API | Count | Percentage | Category |
| :--- | :---: | :---: | :--- |
| T:System.Net.Http.HttpContent | 43 | 22.4% | Behavioral Change |
| T:System.Uri | 33 | 17.2% | Behavioral Change |
| M:Microsoft.Extensions.Configuration.ConfigurationBinder.GetValue''1(Microsoft.Extensions.Configuration.IConfiguration,System.String) | 22 | 11.5% | Binary Incompatible |
| M:System.IO.MemoryStream.#ctor(System.Byte[]) | 14 | 7.3% | Behavioral Change |
| M:System.IO.MemoryStream.#ctor | 12 | 6.2% | Behavioral Change |
| T:System.BinaryData | 7 | 3.6% | Source Incompatible |
| T:System.Text.Json.JsonDocument | 6 | 3.1% | Behavioral Change |
| T:Microsoft.Extensions.Caching.SqlServer.SqlServerCacheOptions | 5 | 2.6% | Source Incompatible |
| M:System.IO.Path.Combine(System.ReadOnlySpan{System.String}) | 4 | 2.1% | Source Incompatible |
| M:System.IO.Compression.ZipArchiveEntry.Open | 3 | 1.6% | Behavioral Change |

The table above is the top 10. See [the complete list](assessment/api-issues/most-frequent-api-issues.md) for every affected API.

## Detailed Reports

- [Aggregate NuGet packages details](assessment/nuget/aggregate-packages.md)
- [Most Frequent API Issues (complete list)](assessment/api-issues/most-frequent-api-issues.md)

### Project Details

- [eShopLegacy.Common\eShopLegacy.Common.csproj](assessment/projects/eShopLegacy.Common.md)
- [eShopLegacy.ProviderIntegrationTests\eShopLegacy.ProviderIntegrationTests.csproj](assessment/projects/eShopLegacy.ProviderIntegrationTests.md)
- [eShopLegacy.Shared.Tests\eShopLegacy.Shared.Tests.csproj](assessment/projects/eShopLegacy.Shared.Tests.md)
- [eShopLegacy.Utilities\eShopLegacy.Utilities.csproj](assessment/projects/eShopLegacy.Utilities.md)
- [eShopLegacyMVC.Host.Tests\eShopLegacyMVC.Host.Tests.csproj](assessment/projects/eShopLegacyMVC.Host.Tests.md)
- [eShopLegacyMVC.Test\eShopLegacyMVC.Test.csproj](assessment/projects/eShopLegacyMVC.Test.md)
- [eShopLegacyMVC\eShopLegacyMVC.csproj](assessment/projects/eShopLegacyMVC.md)


