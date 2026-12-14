#if NET472
using System;
using System.Data.Entity;
using System.Linq;

namespace eShopLegacy.Catalog.Seeding;

public static class CatalogSequenceExecutor
{
    public static int FetchNextValue(Database database, string sequenceName)
    {
        if (database == null)
        {
            throw new ArgumentNullException(nameof(database));
        }

        if (string.IsNullOrWhiteSpace(sequenceName))
        {
            throw new ArgumentException("Sequence name is required.", nameof(sequenceName));
        }

        var query = database.SqlQuery<long>($"SELECT NEXT VALUE FOR {Qualify(sequenceName)}");
        return ConvertToInt(query.Single(), sequenceName);
    }

    private static string Qualify(string sequenceName)
    {
        return sequenceName.Contains(".")
            ? sequenceName
            : $"[dbo].[{sequenceName}]";
    }

    private static int ConvertToInt(long value, string sequenceName)
    {
        if (value > int.MaxValue)
        {
            throw new OverflowException("Sequence allocation would exceed the maximum Int32 value.");
        }

        if (value < int.MinValue)
        {
            throw new OverflowException($"Sequence {sequenceName} returned a negative value outside Int32 range.");
        }

        return (int)value;
    }
}
#else
using System;
using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace eShopLegacy.Catalog.Seeding;

public static class CatalogSequenceExecutor
{
    private static readonly Regex SequenceNamePattern = new(@"^[A-Za-z0-9_\.]+$", RegexOptions.Compiled);

    public static int FetchNextValue(DatabaseFacade database, string sequenceName)
    {
        return FetchNextValueAsync(database, sequenceName).GetAwaiter().GetResult();
    }

    public static async Task<int> FetchNextValueAsync(
        DatabaseFacade database,
        string sequenceName,
        CancellationToken cancellationToken = default)
    {
        if (database == null)
        {
            throw new ArgumentNullException(nameof(database));
        }

        if (string.IsNullOrWhiteSpace(sequenceName))
        {
            throw new ArgumentException("Sequence name is required.", nameof(sequenceName));
        }

        if (!SequenceNamePattern.IsMatch(sequenceName))
        {
            throw new ArgumentException("Sequence name contains invalid characters.", nameof(sequenceName));
        }

        var qualifiedName = sequenceName.Contains(".")
            ? sequenceName
            : $"[dbo].[{sequenceName}]";

        var connection = database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT NEXT VALUE FOR {qualifiedName}";
        command.CommandType = CommandType.Text;
        command.Transaction = database.CurrentTransaction?.GetDbTransaction();
        command.CommandTimeout = database.GetCommandTimeout() ?? 30;

        var shouldClose = connection.State != ConnectionState.Open;

        try
        {
            if (shouldClose)
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            }

            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (result == null || result == DBNull.Value)
            {
                throw new InvalidOperationException($"Sequence {qualifiedName} returned no value.");
            }

            var asLong = Convert.ToInt64(result);
            return ConvertToInt(asLong, qualifiedName);
        }
        finally
        {
            if (shouldClose && connection.State == ConnectionState.Open)
            {
                await connection.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    private static int ConvertToInt(long value, string sequenceName)
    {
        if (value > int.MaxValue)
        {
            throw new OverflowException("Sequence allocation would exceed the maximum Int32 value.");
        }

        if (value < int.MinValue)
        {
            throw new OverflowException($"Sequence {sequenceName} returned a negative value outside Int32 range.");
        }

        return (int)value;
    }
}
#endif
