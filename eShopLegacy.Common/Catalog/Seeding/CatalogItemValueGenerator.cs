#if NET10_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace eShopLegacy.Catalog.Seeding;

public sealed class CatalogItemValueGenerator : ValueGenerator<int>
{
    private sealed class SequenceHolder
    {
        public SequenceHolder()
        {
            Sequence = new CatalogItemHiLoSequence();
        }

        public CatalogItemHiLoSequence Sequence { get; }
    }

    private static readonly ConditionalWeakTable<DbContext, SequenceHolder> Sequences = new();

    public override bool GeneratesTemporaryValues => false;

    public override int Next(EntityEntry entry)
    {
        if (entry == null)
        {
            throw new ArgumentNullException(nameof(entry));
        }

        var context = entry.Context ?? throw new ArgumentException("Entity entry context is required.", nameof(entry));
        var sequence = Sequences.GetValue(context, _ => new SequenceHolder()).Sequence;
        return sequence.GetNextValue(() =>
            CatalogSequenceValueSourceRegistry
                .Get(context)
                .GetNext(context.Database, CatalogSequenceNames.CatalogItems));
    }

    public override ValueTask<int> NextAsync(EntityEntry entry, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return new ValueTask<int>(Next(entry));
    }
}
#endif
