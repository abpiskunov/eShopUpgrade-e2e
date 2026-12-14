# Projects and dependencies analysis

This document provides a comprehensive overview of the projects and their dependencies in the context of upgrading to .NETCoreApp,Version=v10.0.

Detailed findings live alongside this file in `assessment/`. This page is the index: read it first, then open only the documents you need.

## Table of Contents

- [Executive Summary](#executive-summary)
  - [Highlevel Metrics](#highlevel-metrics)
  - [Projects Compatibility](#projects-compatibility)
  - [Package Compatibility](#package-compatibility)
  - [API Compatibility](#api-compatibility)
  - [Binding Redirect Configuration](#binding-redirect-configuration)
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
| Total Projects | 4 | All require upgrade |
| Total NuGet Packages | 62 | 36 need upgrade |
| Total Code Files | 64 |  |
| Total Code Files with Incidents | 40 |  |
| Total Lines of Code | 3853 |  |
| Total Number of Issues | 645 |  |
| Proposed Target Framework | net10.0 |  |
| Estimated LOC to modify | 539+ | at least 14.0% of codebase |

### Projects Compatibility

| Project | Target Framework | Difficulty | Test Coverage | Package Issues | API Issues | Binding Issues | Est. LOC Impact | Description |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| [eShopLegacy.Common\eShopLegacy.Common.csproj](assessment/projects/eShopLegacy.Common.md) | net461 | 🟢 Low | 🧪 Recommended | 2 | 3 | 1 | 3+ | ClassicClassLibrary, Sdk Style = False |
| [eShopLegacy.Utilities\eShopLegacy.Utilities.csproj](assessment/projects/eShopLegacy.Utilities.md) | net461 | 🟢 Low | 🧪 Recommended | 0 | 6 | 1 | 6+ | ClassicClassLibrary, Sdk Style = False |
| [eShopLegacyMVC.Test\eShopLegacyMVC.Test.csproj](assessment/projects/eShopLegacyMVC.Test.md) | net472 | 🔴 High | — | 8 | 67 | 3 | 67+ | ClassicClassLibrary, Sdk Style = False |
| [eShopLegacyMVC\eShopLegacyMVC.csproj](assessment/projects/eShopLegacyMVC.md) | net472 | 🔴 High | 🧪 Recommended | 54 | 463 | 9 | 463+ | Wap, Sdk Style = False |

🧪 **Test Coverage** — projects risky enough to add behavior-locking tests before upgrading, to catch regressions the upgrade may introduce. Requires the **dotnet-test** plugin.

### Package Compatibility

| Status | Count | Percentage |
| :--- | :---: | :---: |
| ✅ Compatible | 26 | 41.9% |
| ⚠️ Incompatible | 25 | 40.3% |
| 🔄 Upgrade Recommended | 11 | 17.7% |
| ***Total NuGet Packages*** | ***62*** | ***100%*** |

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 427 | High - Require code changes |
| 🟡 Source Incompatible | 110 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 2 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 2648 |  |
| ***Total APIs Analyzed*** | ***3187*** |  |

### Binding Redirect Configuration

| Severity | Count | Description |
| :--- | :---: | :--- |
| 🔴Mandatory | 6 | Must be fixed to avoid runtime failures |
| 🟡Potential | 8 | May cause issues in certain scenarios |
| ***Total Binding Issues*** | ***14*** | ***Across 4 project(s)*** |

## Top API Migration Challenges

### Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |
| ASP.NET Framework (System.Web) | 458 | 85.0% | Legacy ASP.NET Framework APIs for web applications (System.Web.*) that don't exist in ASP.NET Core due to architectural differences. ASP.NET Core represents a complete redesign of the web framework. Migrate to ASP.NET Core equivalents or consider System.Web.Adapters package for compatibility. |
| Legacy Configuration System | 18 | 3.3% | Legacy XML-based configuration system (app.config/web.config) that has been replaced by a more flexible configuration model in .NET Core. The old system was rigid and XML-based. Migrate to Microsoft.Extensions.Configuration with JSON/environment variables; use System.Configuration.ConfigurationManager NuGet package as interim bridge if needed. |
| MSMQ & Message Queuing | 11 | 2.0% | Microsoft Message Queue (MSMQ) APIs for Windows-based message queuing that are not supported in .NET Core/.NET. MSMQ is a Windows-specific technology. Migrate to RabbitMQ, Azure Service Bus, or other modern message queues. |
| Deprecated Remoting & Serialization | 3 | 0.6% | Legacy .NET Remoting, BinaryFormatter, and related serialization APIs that are deprecated and removed for security reasons. Remoting provided distributed object communication but had significant security vulnerabilities. Migrate to gRPC, HTTP APIs, or modern serialization (System.Text.Json, protobuf). |

### Most Frequent API Issues

| API | Count | Percentage | Category |
| :--- | :---: | :---: | :--- |
| T:System.Web.Mvc.ActionResult | 35 | 6.5% | Binary Incompatible |
| T:System.Web.Mvc.ViewResult | 18 | 3.3% | Binary Incompatible |
| M:System.Web.Mvc.Controller.View(System.Object) | 13 | 2.4% | Binary Incompatible |
| M:System.Web.Mvc.Controller.#ctor | 12 | 2.2% | Binary Incompatible |
| T:System.Web.HttpContext | 10 | 1.9% | Source Incompatible |
| P:System.Configuration.ConfigurationManager.AppSettings | 9 | 1.7% | Source Incompatible |
| P:System.Web.Mvc.ControllerBase.ViewBag | 9 | 1.7% | Binary Incompatible |
| T:System.Configuration.ConfigurationManager | 9 | 1.7% | Source Incompatible |
| M:System.Web.Mvc.HttpPostAttribute.#ctor | 8 | 1.5% | Binary Incompatible |
| T:System.Web.HttpContextBase | 8 | 1.5% | Source Incompatible |

The table above is the top 10. See [the complete list](assessment/api-issues/most-frequent-api-issues.md) for every affected API.

## Detailed Reports

- [Aggregate NuGet packages details](assessment/nuget/aggregate-packages.md)
- [Most Frequent API Issues (complete list)](assessment/api-issues/most-frequent-api-issues.md)

### Project Details

- [eShopLegacy.Common\eShopLegacy.Common.csproj](assessment/projects/eShopLegacy.Common.md)
- [eShopLegacy.Utilities\eShopLegacy.Utilities.csproj](assessment/projects/eShopLegacy.Utilities.md)
- [eShopLegacyMVC.Test\eShopLegacyMVC.Test.csproj](assessment/projects/eShopLegacyMVC.Test.md)
- [eShopLegacyMVC\eShopLegacyMVC.csproj](assessment/projects/eShopLegacyMVC.md)


