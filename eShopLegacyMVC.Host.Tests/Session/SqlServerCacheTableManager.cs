using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SqlServerCacheTableManager
{
    public async Task CreateAsync(string connectionString, string schemaName, string tableName)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            throw new ArgumentNullException(nameof(connectionString));
        }

        if (string.IsNullOrWhiteSpace(schemaName))
        {
            throw new ArgumentNullException(nameof(schemaName));
        }

        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentNullException(nameof(tableName));
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BuildCreateScript(schemaName, tableName);
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    private static string BuildCreateScript(string schemaName, string tableName)
    {
        var safeSchema = EscapeIdentifier(schemaName);
        var safeTable = EscapeIdentifier(tableName);
        var schemaLiteral = EscapeSqlLiteral(schemaName);
        return $"""
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'{schemaLiteral}')
BEGIN
    EXEC('CREATE SCHEMA [{safeSchema}] AUTHORIZATION [dbo]');
END;

IF OBJECT_ID(N'[{safeSchema}].[{safeTable}]', 'U') IS NULL
BEGIN
    CREATE TABLE [{safeSchema}].[{safeTable}](
        [Id] NVARCHAR(449) NOT NULL PRIMARY KEY,
        [Value] VARBINARY(MAX) NOT NULL,
        [ExpiresAtTime] DATETIMEOFFSET NOT NULL,
        [SlidingExpirationInSeconds] BIGINT NULL,
        [AbsoluteExpiration] DATETIMEOFFSET NULL
    );

    CREATE NONCLUSTERED INDEX [IX_{safeTable}_ExpiresAtTime]
        ON [{safeSchema}].[{safeTable}]([ExpiresAtTime]);
END;
""";
    }

    private static string EscapeIdentifier(string value)
    {
        return value.Replace("]", "]]", StringComparison.Ordinal);
    }

    private static string EscapeSqlLiteral(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }
}
