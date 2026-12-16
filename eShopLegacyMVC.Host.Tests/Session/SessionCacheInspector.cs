using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionCacheInspector
{
    private readonly string _connectionString;
    private readonly string _schema;
    private readonly string _table;

    public SessionCacheInspector(string connectionString, string schema, string table)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _table = table ?? throw new ArgumentNullException(nameof(table));
    }

    public async Task<IReadOnlyList<CacheRow>> GetRowsAsync()
    {
        var results = new List<CacheRow>();

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT [Id], [ExpiresAtTime], [SlidingExpirationInSeconds]
            FROM [{_schema}].[{_table}]
        """;

        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.CloseConnection);
        while (await reader.ReadAsync())
        {
            var id = reader.GetString(0);
            var expires = reader.GetDateTimeOffset(1);
            var sliding = reader.IsDBNull(2) ? (TimeSpan?)null : TimeSpan.FromSeconds(reader.GetInt64(2));
            results.Add(new CacheRow(id, expires, sliding));
        }

        return results;
    }

    public async Task ClearAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = $"""DELETE FROM [{_schema}].[{_table}]""";
        await command.ExecuteNonQueryAsync();
    }

    public sealed record CacheRow(string Id, DateTimeOffset ExpiresAtTime, TimeSpan? SlidingExpiration);
}
