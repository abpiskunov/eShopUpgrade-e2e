# Brand export JSON contract

**Approval:** question `art_01M9SQ7BS40QWZYC93FEYNY1F5` records the consumer owner's agreement to keep the existing `/api/files` endpoint but return UTF-8 `application/json` with `Id` and `Brand` properties using System.Text.Json.

**Implementation summary**

- `Serializing` now produces typed JSON streams with `System.Text.Json` and rejects malformed payloads.
- `BrandExportModel` lives in the shared library, and `BrandExportContentBuilder` centralises creation of HTTP content so both hosts share headers and encoding.
- `FilesController` composes the approved payload through the builder; no BinaryFormatter remains in the repository.
- `WebHelper` exposes `SetCurrentRequestUserAgent` so future hosts can supply request metadata without `HttpContext`.

**Verification**

1. `eShopLegacy.Shared.Tests` validates the wire-format fixture (contoso/fabrikam), non-ASCII handling, serializer stream ownership, malformed-input failure, and the `WebHelper` contract.
2. Manual inspection confirmed the response media type is `application/json; charset=utf-8`, matching the approval.
