DECLARE @schema sysname = N'dbo';
DECLARE @sequence sysname = N'catalog_brand_hilo';
DECLARE @increment int = 10;

IF NOT EXISTS (
    SELECT 1
    FROM sys.sequences
    WHERE name = @sequence
      AND schema_id = SCHEMA_ID(@schema))
BEGIN
    DECLARE @createSql nvarchar(max) =
        N'CREATE SEQUENCE ' + QUOTENAME(@schema) + N'.' + QUOTENAME(@sequence) + N'
AS [bigint]
START WITH 1
INCREMENT BY ' + CAST(@increment AS nvarchar(12)) + N'
MINVALUE -9223372036854775808
MAXVALUE 9223372036854775807
CACHE';

    EXEC(@createSql);
END
ELSE
BEGIN
    DECLARE @existingIncrement int =
        (SELECT CAST(increment AS int)
         FROM sys.sequences
         WHERE name = @sequence
           AND schema_id = SCHEMA_ID(@schema));

    IF (@existingIncrement <> @increment)
    BEGIN
        THROW 51000, 'Sequence [dbo].[catalog_brand_hilo] must increment by 10 to remain compatible with EF6/EF Core writers.', 1);
    END
END;
