#if NET10_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;

namespace eShopLegacy.Catalog.Seeding;

public static class CatalogSequenceValueSourceRegistry
{
    private sealed class SourceHolder
    {
        public SourceHolder(ICatalogSequenceValueSource source)
        {
            Source = source;
        }

        public ICatalogSequenceValueSource Source { get; }
    }

    private static readonly ConditionalWeakTable<DbContext, SourceHolder> Sources = new();

    public static ICatalogSequenceValueSource Get(DbContext context)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        return Sources.GetValue(
            context,
            _ => new SourceHolder(SqlCatalogSequenceValueSource.Instance)).Source;
    }

    public static void Set(DbContext context, ICatalogSequenceValueSource source)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        Sources.Remove(context);
        Sources.Add(context, new SourceHolder(source));
    }
}
#endif
