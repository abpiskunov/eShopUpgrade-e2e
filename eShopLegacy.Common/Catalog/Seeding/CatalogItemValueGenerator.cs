#if NET10_0_OR_GREATER
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace eShopLegacy.Catalog.Seeding;

public sealed class CatalogItemValueGenerator : ValueGenerator<int>
{
    private readonly CatalogItemHiLoSequence _sequence = new();

    public override bool GeneratesTemporaryValues => false;

    public override int Next(EntityEntry entry) =>
        _sequence.GetNextValue(() =>
            CatalogSequenceValueSourceRegistry
                .Get(entry.Context)
                .GetNext(entry.Context.Database, CatalogSequenceNames.CatalogItems));

    public override ValueTask<int> NextAsync(EntityEntry entry, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return new ValueTask<int>(Next(entry));
    }
}
#endif
