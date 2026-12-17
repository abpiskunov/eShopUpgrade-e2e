using System;
using System.Threading.Tasks;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SqlServerTestDatabase : IAsyncDisposable
{
    private readonly string _databaseName;
    private readonly string _masterConnectionString;
    private readonly string _leaseSegment;
    private readonly string _dataSource;
    private bool _isRunning;

    public SqlServerTestDatabase(string? databasePrefix = null, bool requireLease = true)
    {
        var lease = requireLease ? HostTestResourceLease.Require() : HostTestResourceLease.TryGet();
        _leaseSegment = string.IsNullOrWhiteSpace(lease) ? "local" : lease!;
        var prefix = string.IsNullOrWhiteSpace(databasePrefix) ? "eshop_session" : databasePrefix.Trim();
        _databaseName = $"{prefix}_{_leaseSegment}_{Guid.NewGuid():N}";
        var connectionString = Environment.GetEnvironmentVariable("ESHOP_SESSION_TEST_SQL_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ESHOP_SESSION_TEST_SQL_CONNECTION_STRING to an authorized SQL Server connection string with CREATE/DROP DATABASE permissions. " +
                "Tests create a unique database per run and remove it afterward.");
        }

        var builder = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master"
        };
        _masterConnectionString = builder.ConnectionString;
        builder.InitialCatalog = _databaseName;
        _dataSource = builder.DataSource ?? "(unknown)";
        ConnectionString = builder.ConnectionString;
        Log($"Initialized connection string for '{_databaseName}' on '{_dataSource}' (lease '{_leaseSegment}').");
    }

    public string ConnectionString { get; }

    public Task InitializeAsync() => EnsureDatabaseAsync();

    public async Task EnsureRunningAsync()
    {
        if (!_isRunning)
        {
            await EnsureDatabaseAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_isRunning)
        {
            await DropDatabaseAsync();
            _isRunning = false;
        }
    }

    public async Task ExecuteAsync(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentException("SQL must be provided.", nameof(sql));
        }

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private async Task EnsureDatabaseAsync()
    {
        await using var connection = new SqlConnection(_masterConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            CREATE DATABASE [{_databaseName}];
            """;
        await command.ExecuteNonQueryAsync();

        _isRunning = true;
        Log($"Created database '{_databaseName}' on '{_dataSource}'.");
    }

    private async Task DropDatabaseAsync()
    {
        await using var connection = new SqlConnection(_masterConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF DB_ID(N'{_databaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{_databaseName}];
            END
            """;
        await command.ExecuteNonQueryAsync();
        Log($"Dropped database '{_databaseName}' on '{_dataSource}'.");
    }

    private static void Log(string message)
    {
        Console.WriteLine($"[SqlServerTestDatabase] {message}");
    }
}
