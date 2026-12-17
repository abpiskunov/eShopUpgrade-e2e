using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Seeding;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace eShopLegacyMVC.Host.Tests.Catalog;

internal sealed class InMemoryCatalogSequenceValueSource : ICatalogSequenceValueSource
{
    private readonly ConcurrentDictionary<string, int> _values = new(StringComparer.OrdinalIgnoreCase);

    public int GetNext(DatabaseFacade database, string sequenceName)
    {
        if (string.IsNullOrWhiteSpace(sequenceName))
        {
            throw new ArgumentException("Sequence name is required.", nameof(sequenceName));
        }

        return _values.AddOrUpdate(sequenceName, 1, (_, current) =>
        {
            if (current == int.MaxValue)
            {
                throw new OverflowException("Sequence exhausted.");
            }

            return checked(current + 1);
        });
    }

    public Task<int> GetNextAsync(
        DatabaseFacade database,
        string sequenceName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(GetNext(database, sequenceName));
    }
}
