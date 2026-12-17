using System;
using System.Threading.Tasks;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SqlServerTestDatabase : IAsyncDisposable
{
    private readonly string _databaseName;
    private readonly string _masterConnectionString;
    private readonly bool _usesExternalServer;
    private readonly string? _localDbInstanceName;
    private bool _isRunning;

    public SqlServerTestDatabase()
    {
        _databaseName = $"eshop_session_{Guid.NewGuid():N}";
        var connectionString = Environment.GetEnvironmentVariable("ESHOP_SESSION_TEST_SQL_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            _usesExternalServer = true;
            var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
            _masterConnectionString = builder.ConnectionString;
            builder.InitialCatalog = _databaseName;
            ConnectionString = builder.ConnectionString;
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new InvalidOperationException(
                "Set ESHOP_SESSION_TEST_SQL_CONNECTION_STRING when running on non-Windows hosts. " +
                "Tests create and drop a uniquely named eshop_session_* database; never use a live cache database.");
        }

        _usesExternalServer = false;
        _localDbInstanceName = "eShopSession";
        LocalDbUtility.EnsureInstance(_localDbInstanceName);
        _masterConnectionString = LocalDbUtility.BuildConnectionString(_localDbInstanceName, "master");
        ConnectionString = LocalDbUtility.BuildConnectionString(_localDbInstanceName, _databaseName);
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
        if (_usesExternalServer)
        {
            await using var connection = new SqlConnection(_masterConnectionString);
            await connection.OpenAsync();

            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                CREATE DATABASE [{_databaseName}];
                """;
            await command.ExecuteNonQueryAsync();
        }
        else
        {
            LocalDbUtility.CreateOrReplaceDatabase(_localDbInstanceName!, _databaseName);
        }

        _isRunning = true;
    }

    private async Task DropDatabaseAsync()
    {
        if (_usesExternalServer)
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
        }
        else
        {
            LocalDbUtility.DropDatabase(_localDbInstanceName!, _databaseName);
        }
    }
}
