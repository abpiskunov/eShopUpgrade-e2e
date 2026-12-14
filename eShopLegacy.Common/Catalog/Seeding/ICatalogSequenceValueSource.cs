#if NET10_0_OR_GREATER
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace eShopLegacy.Catalog.Seeding;

public interface ICatalogSequenceValueSource
{
    int GetNext(DatabaseFacade database, string sequenceName);

    Task<int> GetNextAsync(
        DatabaseFacade database,
        string sequenceName,
        CancellationToken cancellationToken = default);
}

internal sealed class SqlCatalogSequenceValueSource : ICatalogSequenceValueSource
{
    public static SqlCatalogSequenceValueSource Instance { get; } = new();

    private SqlCatalogSequenceValueSource()
    {
    }

    public int GetNext(DatabaseFacade database, string sequenceName) =>
        CatalogSequenceExecutor.FetchNextValue(database, sequenceName);

    public Task<int> GetNextAsync(
        DatabaseFacade database,
        string sequenceName,
        CancellationToken cancellationToken = default) =>
        CatalogSequenceExecutor.FetchNextValueAsync(database, sequenceName, cancellationToken);
}
#endif
