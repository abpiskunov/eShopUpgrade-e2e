using System;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

public class CatalogItemHiLoSequence : HiLoSequenceGenerator
{
    public CatalogItemHiLoSequence(int increment = 10) : base(increment)
    {
    }

    public int GetNextValue(Func<int> reserveHi)
    {
        return NextValue(reserveHi);
    }
}
