using System;
using System.IO;

namespace eShopLegacy.Catalog.Seeding;

public static class CatalogSchemaScripts
{
    public static string Preflight => Load("Catalog.Preflight.sql");

    // A deployment-runner batch, never called by the startup initializer.
    public static string Deployment =>
        "SET XACT_ABORT ON; BEGIN TRY BEGIN TRANSACTION; " +
        "DECLARE @lock int; EXEC @lock=sys.sp_getapplock @Resource=N'CatalogSchemaDeployment', " +
        "@LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=60000; " +
        "IF @lock < 0 THROW 51000, 'Catalog deployment lock failed.', 1; " +
        Execute(Load("Catalog.Schema.sql")) +
        Execute(CatalogSequenceScripts.CatalogItem) +
        Execute(CatalogSequenceScripts.CatalogBrand) +
        Execute(CatalogSequenceScripts.CatalogType) +
        Execute(Preflight) +
        "COMMIT; END TRY BEGIN CATCH IF @@TRANCOUNT > 0 ROLLBACK; THROW; END CATCH;";

    private static string Execute(string sql) => "EXEC(N'" + sql.Replace("'", "''") + "');";

    private static string Load(string name)
    {
        using var stream = typeof(CatalogSchemaScripts).Assembly
            .GetManifestResourceStream("eShopLegacy.Resources.Sql." + name)
            ?? throw new InvalidOperationException($"Catalog SQL resource {name} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
