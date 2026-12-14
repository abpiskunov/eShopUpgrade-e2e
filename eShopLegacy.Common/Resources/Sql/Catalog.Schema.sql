DECLARE @tables int = (SELECT COUNT(*) FROM sys.tables
    WHERE schema_id=SCHEMA_ID(N'dbo') AND name IN (N'Catalog', N'CatalogBrand', N'CatalogType'));
IF @tables NOT IN (0,3)
    THROW 51000, 'Partial catalog schema exists. Restore/reconcile through the deployment owner.', 1;
IF @tables=0
BEGIN
    CREATE TABLE dbo.CatalogBrand (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_dbo.CatalogBrand] PRIMARY KEY,
        Brand nvarchar(100) NOT NULL);
    CREATE TABLE dbo.CatalogType (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_dbo.CatalogType] PRIMARY KEY,
        Type nvarchar(100) NOT NULL);
    CREATE TABLE dbo.Catalog (
        Id int NOT NULL CONSTRAINT [PK_dbo.Catalog] PRIMARY KEY,
        Name nvarchar(50) NOT NULL,
        Description nvarchar(max) NULL,
        Price decimal(18,2) NOT NULL,
        PictureFileName nvarchar(max) NOT NULL,
        CatalogTypeId int NOT NULL,
        CatalogBrandId int NOT NULL,
        AvailableStock int NOT NULL,
        RestockThreshold int NOT NULL,
        MaxStockThreshold int NOT NULL,
        OnReorder bit NOT NULL,
        CONSTRAINT [FK_dbo.Catalog_dbo.CatalogBrand_CatalogBrandId]
            FOREIGN KEY (CatalogBrandId) REFERENCES dbo.CatalogBrand(Id) ON DELETE CASCADE,
        CONSTRAINT [FK_dbo.Catalog_dbo.CatalogType_CatalogTypeId]
            FOREIGN KEY (CatalogTypeId) REFERENCES dbo.CatalogType(Id) ON DELETE CASCADE);
    CREATE INDEX IX_CatalogBrandId ON dbo.Catalog(CatalogBrandId);
    CREATE INDEX IX_CatalogTypeId ON dbo.Catalog(CatalogTypeId);
END;
