using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace eShopLegacy.Catalog.Seeding;

internal static class CatalogSequenceInstaller
{
    public static async Task EnsureSequencesAsync(
        DatabaseFacade database,
        CancellationToken cancellationToken = default)
    {
        if (database == null)
        {
            throw new ArgumentNullException(nameof(database));
        }

        await database.ExecuteSqlRawAsync(CatalogSequenceScripts.CatalogItem, cancellationToken)
            .ConfigureAwait(false);
        await database.ExecuteSqlRawAsync(CatalogSequenceScripts.CatalogBrand, cancellationToken)
            .ConfigureAwait(false);
        await database.ExecuteSqlRawAsync(CatalogSequenceScripts.CatalogType, cancellationToken)
            .ConfigureAwait(false);
    }
}
