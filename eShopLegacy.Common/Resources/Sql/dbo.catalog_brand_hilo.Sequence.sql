IF OBJECT_ID(N'dbo.catalog_brand_hilo', N'SO') IS NULL
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.CatalogBrand)
        THROW 51000, 'Missing catalog_brand_hilo on populated brands. Reconcile through the owner.', 1;
    CREATE SEQUENCE dbo.catalog_brand_hilo AS bigint START WITH 1 INCREMENT BY 10 NO CYCLE;
END;
IF EXISTS (SELECT 1 FROM sys.sequences WHERE object_id=OBJECT_ID(N'dbo.catalog_brand_hilo')
    AND (TYPE_NAME(user_type_id)<>'bigint' OR CONVERT(bigint,increment)<>10
        OR is_cycling=1 OR is_exhausted=1 OR CONVERT(bigint,start_value)<1))
    THROW 51000, 'catalog_brand_hilo is incompatible with ten-ID reservations.', 1;
DECLARE @next decimal(38,0) = (SELECT CASE WHEN last_used_value IS NULL
    THEN CONVERT(decimal(38,0),start_value) ELSE CONVERT(decimal(38,0),current_value)+10 END
    FROM sys.sequences WHERE object_id=OBJECT_ID(N'dbo.catalog_brand_hilo'));
IF @next > 2147483638 OR @next <= COALESCE((SELECT MAX(Id) FROM dbo.CatalogBrand),0)
    THROW 51000, 'catalog_brand_hilo next block overflows or overlaps IDs. Never restart it.', 1;
