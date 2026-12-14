# Brand export JSON contract

**Approval:** question `art_01M9SVAJNDQ8KNKGCQRH87HKCW` (key `brand-export-contract`) records the consumer owner's agreement to keep `/api/files` but return the UTF-8 `application/json` payload `[{ "Id": 1, "Brand": "Contoso" }, { "Id": 2, "Brand": "Fabrikam" }]` serialized with System.Text.Json.

**Dependency and build decisions**

- eShopLegacy.Common and eShopLegacy.Utilities multi-target `net472;net10.0` with stable `Microsoft.EntityFrameworkCore.SqlServer` **10.0.0** and `System.Security.Cryptography.Pkcs` **11.0.1**, removing earlier previews and the GHSA-846f-f764-76mx / GHSA-2fmv-rv2c-59x7 advisories flagged on 10.0.0.
- `Directory.Packages.props` scopes `ManagePackageVersionsCentrally` to eShopLegacy.Common, eShopLegacy.Utilities, and eShopLegacy.Shared.Tests so legacy `packages.config` projects retain their existing restore flow.
- `eShopLegacy.Shared.Tests` now targets `net10.0;net472` and references `Microsoft.NETFramework.ReferenceAssemblies` when building the Framework target from the SDK toolset, matching the shared-library TFMs.

**Implementation summary**

- `Serializing` produces typed System.Text.Json streams, rewinds both owned and caller-supplied streams, and replays deserialization on the same `Stream` while rejecting malformed payloads.
- `BrandExportContentBuilder` snapshots the DTOs, emits `StreamContent` with `application/json; charset=utf-8`, and disposes the owned stream together with the content to align with HttpContent expectations.
- `FilesController` projects `ICatalogService` brands into `BrandExportModel`, feeds them through the shared builder, and no longer references BinaryFormatter helpers.
- `WebHelper.UserAgent` still surfaces the System.Web value for `_Layout.cshtml`, while the new `WebHelper.ResolveUserAgent` gives future hosts an explicit request-value API; non-System.Web callers now receive a clear InvalidOperationException if they attempt to read the property instead of supplying a value.
- `eShopLegacyMVC.Test` now references `System.Web.Http`, `System.Net.Http.Formatting`, and `System.Buffers` so the legacy test harness can instantiate the API controller and load the same System.Text.Json dependency set that powers the new export path.

**Verification**

1. `dotnet build eShopLegacy.Common/eShopLegacy.Common.csproj -f net10.0`, `dotnet build ... -f net472`, and matching commands for `eShopLegacy.Utilities` verified both TFMs compile against the centrally-managed stable packages.
2. `dotnet test eShopLegacy.Shared.Tests/eShopLegacy.Shared.Tests.csproj -f net10.0 --nologo` and `-f net472 --nologo` exercised the approved fixture, empty/non-ASCII brands, serializer stream ownership, repeated deserialization, and WebHelper behavior on and off System.Web.
3. `.tools/nuget.exe restore eShopLegacyMVC.sln -SolutionDirectory .`, `msbuild eShopLegacyMVC.Test/eShopLegacyMVC.Test.csproj /p:Configuration=Debug /p:Platform=AnyCPU /nodeReuse:false`, and `vstest.console.exe eShopLegacyMVC.Test\bin\Debug\eShopLegacyMVC.Test.dll /Framework:Framework45` ran the new `FilesControllerExportTests.Get_ReturnsApprovedJsonPayloadAsync`, which asserts the HTTP status, headers, and payload content exactly match the approved contract with the restored System.Web API dependencies.
