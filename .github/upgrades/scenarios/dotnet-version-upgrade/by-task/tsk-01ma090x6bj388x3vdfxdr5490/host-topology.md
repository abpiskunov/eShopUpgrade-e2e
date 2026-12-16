# Wave 2 host topology

## Project isolation

- `eShopLegacyMVC` is now an SDK-style ASP.NET Core host targeting **net10.0**. It wires `Program.cs`, controller discovery, routing and hosting defaults without pulling System.Web dependencies or legacy assets. The permanent `eShopLegacyMVC.Host.Tests` MSTest project boots the new host with `WebApplicationFactory<Program>` and asserts the `/health` contract, so every change exercises a runnable server.
- `eShopLegacyMVC.Legacy` preserves the original MVC5 Web Application Project, including Global.asax, App_Start registration, Views, content, packages.config and publish profiles. Its assembly and namespaces remain `eShopLegacyMVC` so Global.asax, Identity and configuration type strings still bind. A dedicated Windows-only `eShopLegacyMVC.Legacy.sln` (Legacy + tests + shared libraries) keeps restore, build and publish isolated from the cross-platform solution.
- The original MSTest project continues to target net472 and now references `..\eShopLegacyMVC.Legacy\eShopLegacyMVC.csproj`, so existing controller and infrastructure tests compile against the rollback host without retargeting.
- Shared libraries (`eShopLegacy.Common`, `eShopLegacy.Utilities`) still multi-target `net472;net10.0`; no net472 target was removed for legacy consumers.

## Deployment boundaries

- Windows rollback uses `C:\studio-tools\vs-buildtools-18\MSBuild\Current\Bin\MSBuild.exe eShopLegacyMVC.Legacy.sln` plus filesystem publish (`DeployOnBuild=true;WebPublishMethod=FileSystem`) to stage `Global.asax`, `Web.config`, views, scripts and dependency binaries. The publish root contains the same content as the legacy `obj\`/`bin` layout, so existing IIS packages continue to function.
- Linux/CI builds call `dotnet build eShopLegacyMVC/eShopLegacyMVC.csproj` and `dotnet test eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj`, which no longer traverse System.Web code paths. `dotnet` is not used for the rollback solution; NuGet/MSBuild handles packages.config restore under Windows.

## Cutover notes

- Each host keeps its own URL surface: `/health` on Core is lightweight and unauthenticated, while the legacy project still exposes MVC catalog routes, OWIN identity pages and Web API endpoints. The Core host will gradually implement those routes, but during this task the only guaranteed endpoint is `/health`.
- Legacy Forms/Auth cookie material and session identifiers are **not portable** to ASP.NET Core. Operators must cut over interactively and coordinate sign-ins; the new host will introduce its own authentication middleware later. Session and cookie configuration therefore stay independent per host, and no automatic fallback between them is implied.
- Catalog DDL ownership stays with the Ops-run `CatalogSchemaDeploymentJob`. Both hosts are **DML-only**, and `Global.asax` continues to set `Database.SetInitializer<CatalogDBContext>(null)` so the legacy host does not attempt schema creation during rollback scenarios. Additive-only changes still apply via the existing SQL job. Cutover remains a human-controlled switch once Core reaches feature parity.
