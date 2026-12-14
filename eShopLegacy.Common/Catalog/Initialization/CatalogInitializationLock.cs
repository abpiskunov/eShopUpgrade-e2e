#if NET10_0_OR_GREATER
using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace eShopLegacy.Catalog.Initialization;

public sealed class CatalogInitializationLock : IAsyncDisposable
{
    private readonly SqlConnection _connection;
    private readonly string _resource;
    private bool _released;

    private CatalogInitializationLock(SqlConnection connection, string resource)
    {
        _connection = connection;
        _resource = resource;
    }

    public static async Task<CatalogInitializationLock> AcquireAsync(
        string connectionString,
        string resource,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Connection string is required.", nameof(connectionString));
        }

        var connection = new SqlConnection(connectionString);
        try
        {
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = "EXEC @result = sp_getapplock @Resource=@resource, @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=@timeout;";
        command.CommandType = CommandType.Text;
        command.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = resource });
        command.Parameters.Add(new SqlParameter("@timeout", SqlDbType.Int) { Value = (int)timeout.TotalMilliseconds });
        var resultParameter = new SqlParameter("@result", SqlDbType.Int)
        {
            Direction = ParameterDirection.Output
        };
        command.Parameters.Add(resultParameter);

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        var result = Convert.ToInt32(resultParameter.Value);
        if (result < 0)
        {
            throw new InvalidOperationException($"Failed to acquire catalog initialization lock (result code {result}).");
        }

        return new CatalogInitializationLock(connection, resource);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_released)
        {
            return;
        }

        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = "EXEC sp_releaseapplock @Resource=@resource, @LockOwner='Session';";
            command.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = _resource });
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
        finally
        {
            _released = true;
            await _connection.DisposeAsync().ConfigureAwait(false);
        }
    }
}
#endif
