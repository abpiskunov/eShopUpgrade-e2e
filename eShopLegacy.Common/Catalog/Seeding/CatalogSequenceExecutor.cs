#if NET472
using System;
using System.Data.Entity;
using System.Linq;

namespace eShopLegacy.Catalog.Seeding;

public static class CatalogSequenceExecutor
{
    public static int FetchNextValue(Database database, string sequenceName)
    {
        if (database == null)
        {
            throw new ArgumentNullException(nameof(database));
        }

        if (string.IsNullOrWhiteSpace(sequenceName))
        {
            throw new ArgumentException("Sequence name is required.", nameof(sequenceName));
        }

        var query = database.SqlQuery<long>($"SELECT NEXT VALUE FOR {sequenceName}");
        return (int)query.Single();
    }
}
#endif
