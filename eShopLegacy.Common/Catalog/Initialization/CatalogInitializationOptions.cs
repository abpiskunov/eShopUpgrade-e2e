#if NET10_0_OR_GREATER
using System;

namespace eShopLegacy.Catalog.Initialization;

public sealed class CatalogInitializationOptions
{
    private string _lockResource = "CatalogInitialization";
    private TimeSpan _lockTimeout = TimeSpan.FromSeconds(30);
    private TimeSpan _commandTimeout = TimeSpan.FromSeconds(30);

    public bool UseMockData { get; set; }

    public bool ForceReinitialize { get; set; }

    public string ApplicationLockResource
    {
        get => _lockResource;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Lock resource name is required.", nameof(value));
            }

            _lockResource = value.Trim();
        }
    }

    public TimeSpan LockTimeout
    {
        get => _lockTimeout;
        set
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Lock timeout must be positive.");
            }

            _lockTimeout = value;
        }
    }

    public TimeSpan CommandTimeout
    {
        get => _commandTimeout;
        set
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Command timeout must be positive.");
            }

            _commandTimeout = value;
        }
    }

    public bool ReplacePicturesAfterSeeding { get; set; } = true;
}
#endif
