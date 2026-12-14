# Catalog seeding overlap, assets and toggles

## Resource ownership and deployment boundary

- **Library ownership.** `eShopLegacy.Common` now embeds all catalog CSV/ZIP assets and hi/lo SQL scripts as `eShopLegacy.Resources.Setup.*` and `eShopLegacy.Resources.Sql.*`. Both NET472 and NET10 consumers read the same strongly named resources via `EmbeddedCatalogSeedFileProvider`.
- **Legacy host copies.** The retained System.Web host still links the Setup folder into its content output so Windows deployments receive the exact CSV/Zips they always expected. This keeps the host's packaging story unchanged while the shared library becomes the single source of truth for new consumers.
- **Additive sequence management.** `CatalogSequenceInstaller` executes the embedded scripts after stripping `USE` statements so the active database is never replaced. The scripts only `CREATE` missing sequences; no destructive schema statements were added.
- **Pictures and file sinks.** `FileSystemCatalogPictureSink` now stages replacements before overwriting individual files, so invalid archives or partial extracts do not delete existing pictures. Hosts that point the sink at alternate storage can keep their overrides.
- **Next owner transition.** Task 4 still owns the cross-host deployment plan that retires the duplicate host copies. Until then, Common owns the authoritative resources and the MVC project carries linked copies purely for legacy deployment compatibility.

## Toggle semantics

- **`UseMockData`.** When true, Autofac skips registering `CatalogDBInitializer`; no database seeding or picture replacement occurs. This mirrors the legacy behavior and is unchanged by the extraction.
- **`UseCustomizationData`.** Passed into `CatalogSeedOptions`. When `false`, `CatalogSeedDataSource` always falls back to `CatalogSeedDefaults` regardless of file presence, guaranteeing a working populated catalog. When `true`, the following inputs must exist side-by-side:
  - `CatalogBrands.csv`, `CatalogTypes.csv`, `CatalogItems.csv` (UTF-8, invariant headers) and `CatalogItems.zip` in the configured seed path; missing CSVs fall back to defaults, but a missing ZIP now throws to prevent picture loss.
  - Lookups for brands/types must still match the provided CSV values; mismatches fail fast so EF data stays consistent with the CSV payload.
- **Picture archival expectations.** Hosts calling `ReplacePicturesFromArchive` must provide a valid ZIP stream. Existing pictures are preserved unless a new entry with the same name overwrites it. No background cleanup runs, so legacy deployments retain their existing custom files.

## Operational guidance

- **Resource paths.** Embedded resources live under `eShopLegacy.Common/Resources/{Setup|Sql}` and are referenced at runtime via `eShopLegacy.Resources.*`. The MVC project continues to deploy copies under `bin/Setup` for Windows-friendly file distribution. Future EF Core consumers should reference the embedded provider directly.
- **Deployment safety.** Seeders never delete rows or reseed populated tables; they only insert missing rows and ensure hi/lo sequences exist. Picture replacement is now transactional-on-file to avoid accidental data loss.
- **UseMockData/UseCustomizationData coordination.** `UseMockData=true` completely bypasses new seed logic, regardless of `UseCustomizationData`. To test CSV ingestion without touching production data, set `UseMockData=false` and `UseCustomizationData=true` with the CSV/ZIP bundle staged in the host's content root.

This captures the additive overlap for catalog data so later tasks can flip the single-owner switch without rediscovering the resource layout or the required deployment toggles.
