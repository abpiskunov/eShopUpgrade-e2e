-- SQL Server 2017+; metadata visibility is required for the runtime login.
DECLARE @expected TABLE (TableName sysname, ColumnName sysname, TypeName sysname,
    MaxLength smallint, Nullable bit, IsIdentity bit, PrecisionValue tinyint, ScaleValue tinyint);
INSERT @expected VALUES
('CatalogBrand','Id','int',4,0,1,10,0), ('CatalogBrand','Brand','nvarchar',200,0,0,0,0),
('CatalogType','Id','int',4,0,1,10,0), ('CatalogType','Type','nvarchar',200,0,0,0,0),
('Catalog','Id','int',4,0,0,10,0), ('Catalog','Name','nvarchar',100,0,0,0,0),
('Catalog','Description','nvarchar',-1,1,0,0,0), ('Catalog','Price','decimal',9,0,0,18,2),
('Catalog','PictureFileName','nvarchar',-1,0,0,0,0),
('Catalog','CatalogTypeId','int',4,0,0,10,0), ('Catalog','CatalogBrandId','int',4,0,0,10,0),
('Catalog','AvailableStock','int',4,0,0,10,0), ('Catalog','RestockThreshold','int',4,0,0,10,0),
('Catalog','MaxStockThreshold','int',4,0,0,10,0), ('Catalog','OnReorder','bit',1,0,0,1,0);
IF EXISTS (
    SELECT 1 FROM @expected e
    LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(N'dbo.'+e.TableName) AND c.name=e.ColumnName
    WHERE c.column_id IS NULL OR TYPE_NAME(c.user_type_id)<>e.TypeName OR c.max_length<>e.MaxLength
      OR c.is_nullable<>e.Nullable OR c.is_identity<>e.IsIdentity
      OR c.precision<>e.PrecisionValue OR c.scale<>e.ScaleValue)
    THROW 51000, 'Catalog columns do not match the retained EF6 mapping. No automatic repair is permitted.', 1;
IF EXISTS (
    SELECT 1 FROM @expected e JOIN sys.columns c ON c.object_id=OBJECT_ID(N'dbo.'+e.TableName)
    WHERE c.is_computed=0 AND c.is_nullable=0 AND c.is_identity=0 AND c.default_object_id=0
      AND NOT EXISTS (SELECT 1 FROM @expected x WHERE x.TableName=e.TableName AND x.ColumnName=c.name))
    THROW 51000, 'An extra required catalog column prevents legacy/new inserts.', 1;
IF EXISTS (
    SELECT 1 FROM (VALUES ('Catalog'),('CatalogBrand'),('CatalogType')) t(name)
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic
            ON ic.object_id=i.object_id AND ic.index_id=i.index_id
        WHERE i.object_id=OBJECT_ID(N'dbo.'+t.name) AND i.is_primary_key=1
          AND ic.key_ordinal=1 AND COL_NAME(ic.object_id,ic.column_id)='Id'
          AND (SELECT COUNT(*) FROM sys.index_columns k WHERE k.object_id=i.object_id
                AND k.index_id=i.index_id AND k.key_ordinal>0)=1))
    THROW 51000, 'Catalog primary keys are incompatible.', 1;
IF EXISTS (
    SELECT 1 FROM (VALUES ('CatalogBrandId','CatalogBrand'),('CatalogTypeId','CatalogType')) e(col,principal)
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON f.object_id=fc.constraint_object_id
        WHERE f.parent_object_id=OBJECT_ID(N'dbo.Catalog')
          AND f.referenced_object_id=OBJECT_ID(N'dbo.'+e.principal)
          AND COL_NAME(fc.parent_object_id,fc.parent_column_id)=e.col
          AND COL_NAME(fc.referenced_object_id,fc.referenced_column_id)='Id'
          AND f.delete_referential_action=1 AND f.update_referential_action=0
          AND f.is_disabled=0 AND f.is_not_trusted=0
          AND (SELECT COUNT(*) FROM sys.foreign_key_columns k WHERE k.constraint_object_id=f.object_id)=1))
    THROW 51000, 'Catalog foreign keys must be trusted, required and cascading as in EF6.', 1;
IF EXISTS (
    SELECT 1 FROM (VALUES ('catalog_hilo'),('catalog_brand_hilo'),('catalog_type_hilo')) e(name)
    LEFT JOIN sys.sequences s ON s.name=e.name AND s.schema_id=SCHEMA_ID(N'dbo')
    WHERE s.object_id IS NULL OR TYPE_NAME(s.user_type_id)<>'bigint'
       OR CONVERT(bigint,s.increment)<>10 OR s.is_cycling=1 OR s.is_exhausted=1
       OR CONVERT(bigint,s.start_value)<1)
    THROW 51000, 'Catalog sequences must exist, use bigint/increment ten and never cycle or be exhausted.', 1;
