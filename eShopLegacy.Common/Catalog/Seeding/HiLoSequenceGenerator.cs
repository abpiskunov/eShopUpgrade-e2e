using System;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

public abstract class HiLoSequenceGenerator
{
    private readonly int _increment;
    private readonly object _sequenceLock = new();
    private int _current = -1;
    private int _remaining;

    protected HiLoSequenceGenerator(int increment = 10)
    {
        if (increment <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(increment));
        }

        _increment = increment;
    }

    protected int NextValue(Func<int> loadNextHi)
    {
        if (loadNextHi == null)
        {
            throw new ArgumentNullException(nameof(loadNextHi));
        }

        lock (_sequenceLock)
        {
            if (_remaining == 0)
            {
                _current = loadNextHi();
                _remaining = _increment - 1;
                return _current;
            }

            _remaining--;
            return ++_current;
        }
    }
}
