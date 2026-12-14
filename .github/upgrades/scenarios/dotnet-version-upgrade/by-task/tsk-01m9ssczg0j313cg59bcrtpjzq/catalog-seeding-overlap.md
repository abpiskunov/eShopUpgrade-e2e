# Catalog seeding overlap, assets and toggles

## Resource ownership and deployment boundary

- **Library ownership.** `eShopLegacy.Common` now embeds all catalog CSV/ZIP assets and hi/lo SQL scripts as `eShopLegacy.Resources.Setup.*` and `eShopLegacy.Resources.Sql.*`. Both NET472 and NET10 consumers read the same strongly named resources via `EmbeddedCatalogSeedFileProvider`.
- **Legacy host copies.** The retained System.Web host still links the Setup folder into its content output so Windows deployments receive the exact CSV/Zips they always expected. This keeps the host's packaging story unchanged while the shared library becomes the single source of truth for new consumers.
- **Sequence management safety.** `CatalogSequenceInstaller` still strips `USE` statements before executing each embedded script so the active database stays selected, but every script unconditionally issues `CREATE SEQUENCE [dbo].[catalog*_hilo] ... INCREMENT BY 10`. Because there are no guards, the installer remains safe only when `CreateDatabaseIfNotExists<CatalogDBContext>` runs against a brand-new database; do not run it on a populated schema.
- **Pictures and file sinks.** `FileSystemCatalogPictureSink` now stages replacements before overwriting individual files, so invalid archives or partial extracts do not delete existing pictures. Hosts that point the sink at alternate storage can keep their overrides.
- **Next owner transition.** Task 4 still owns the cross-host deployment plan that retires the duplicate host copies. Until then, Common owns the authoritative resources and the MVC project carries linked copies purely for legacy deployment compatibility.

## Toggle semantics

- **`UseMockData`.** When true, Autofac still registers `CatalogDBInitializer` so tests can resolve it, but `Global.asax` never calls `Database.SetInitializer`, meaning no seeding or picture replacement runs. With `UseMockData=false`, the initializer is registered and activated as before.
- **`UseCustomizationData`.** Passed into `CatalogSeedOptions`. When `false`, `CatalogSeedDataSource` always falls back to `CatalogSeedDefaults` regardless of file presence, guaranteeing a working populated catalog. When `true`, the following host-provided inputs must exist side-by-side:
  - `CatalogBrands.csv`, `CatalogTypes.csv`, `CatalogItems.csv` (UTF-8, invariant headers) and `CatalogItems.zip` in the configured seed path. The MVC host now uses only the physical file-system provider, so missing CSVs cause the data source to fall back to defaults and missing ZIP files throw to prevent picture loss.
  - Lookups for brands/types must still match the provided CSV values; mismatches fail fast so EF data stays consistent with the CSV payload.
- **Picture archival expectations.** Hosts calling `ReplacePicturesFromArchive` must provide a valid ZIP stream. Entries overwrite matching files after a staged extract, but the per-file `File.Copy(..., overwrite: true)` is not transactional, so partially copied archives may mix old and new assets. No background cleanup runs, so legacy deployments retain their existing custom files.

## Operational guidance

- **Resource paths.** Embedded resources live under `eShopLegacy.Common/Resources/{Setup|Sql}` and are referenced at runtime via `eShopLegacy.Resources.*`. The MVC project continues to deploy copies under `bin/Setup` for Windows-friendly file distribution. Future EF Core consumers should reference the embedded provider directly.
- **Deployment safety.** The public seeders do not check for existing rows or sequences, so they must stay scoped to the `CreateDatabaseIfNotExists` flow. Running them manually against a populated database can fail or duplicate rows. Picture replacement stages files first but still copies entries individually, so treat it as best-effort rather than transactional.
- **UseMockData/UseCustomizationData coordination.** `UseMockData=true` completely bypasses new seed logic, regardless of `UseCustomizationData`. To test CSV ingestion without touching production data, set `UseMockData=false` and `UseCustomizationData=true` with the CSV/ZIP bundle staged in the host's content root.

This captures the additive overlap for catalog data so later tasks can flip the single-owner switch without rediscovering the resource layout or the required deployment toggles.
