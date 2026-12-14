#if NET472
using System;
using System.Data.Entity;
using System.Linq;

namespace eShopLegacy.Catalog.Seeding;

internal static class CatalogSequenceInstaller
{
    public static void EnsureSequences(Database database)
    {
        if (database == null)
        {
            throw new ArgumentNullException(nameof(database));
        }

        database.ExecuteSqlCommand(NormalizeScript(CatalogSequenceScripts.CatalogItem));
        database.ExecuteSqlCommand(NormalizeScript(CatalogSequenceScripts.CatalogBrand));
        database.ExecuteSqlCommand(NormalizeScript(CatalogSequenceScripts.CatalogType));
    }

    private static string NormalizeScript(string script)
    {
        if (string.IsNullOrWhiteSpace(script))
        {
            return string.Empty;
        }

        // Remove USE statements so the current connection database is preserved.
        var lines = script
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

        return string.Join(Environment.NewLine,
            lines.Where(line => !line.TrimStart().StartsWith("USE ", StringComparison.OrdinalIgnoreCase)));
    }
}
#endif
