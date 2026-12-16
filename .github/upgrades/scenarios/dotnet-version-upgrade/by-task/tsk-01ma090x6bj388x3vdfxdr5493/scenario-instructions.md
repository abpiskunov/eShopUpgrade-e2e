# Build tool decisions

## Build Tool Decisions

- **eShopLegacyMVC.csproj**: `dotnet build` (SDK-style ASP.NET Core, net10.0).
- **eShopLegacyMVC.Host.Tests.csproj**: `dotnet build` / `dotnet test` (SDK-style net10.0).

Keep SQL tests distinct from unit-contract evidence. Their required disposable SQL server and persistent shared key-ring setup are described in [task.md](task.md). No central-manifest, Program.cs, shared-layout, or rollback-host changes are authorized here.
