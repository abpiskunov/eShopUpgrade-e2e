## Build Tool Decisions
- **eShopLegacy.Common.csproj**: `dotnet build` (SDK-style multi-target library without desktop-specific assets)
- **eShopLegacy.Utilities.csproj**: `dotnet build` (SDK-style multi-target library without desktop-specific assets)
- **eShopLegacy.Shared.Tests.csproj**: `dotnet build` / `dotnet test` (SDK-style test project)
- **eShopLegacyMVC.csproj**: `msbuild.exe` (non-SDK System.Web project with packages.config and WebApplication targets)
