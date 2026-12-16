using System;
using System.Threading.Tasks;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SqlServerTestDatabase : IAsyncDisposable, IDisposable
{
    private readonly MsSqlTestcontainer _container;
    private bool _isRunning;

    public SqlServerTestDatabase()
    {
        _container = new TestcontainersBuilder<MsSqlTestcontainer>()
            .WithDatabase(new MsSqlTestcontainerConfiguration
            {
                Password = "yourStrong(!)Password",
            })
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .WithName($"eshop-session-sql-{Guid.NewGuid():N}")
            .WithCleanUp(true)
            .Build();
    }

    public string ConnectionString => _container.ConnectionString;

    public bool IsRunning => _isRunning;

    public async Task InitializeAsync()
    {
        await StartAsync();
    }

    public async Task StartAsync()
    {
        await _container.StartAsync();
        _isRunning = true;
    }

    public async Task StopAsync()
    {
        if (!_isRunning)
        {
            return;
        }

        await _container.StopAsync();
        _isRunning = false;
    }

    public async Task EnsureRunningAsync()
    {
        if (!_isRunning)
        {
            await StartAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    public void Dispose()
    {
        _container.DisposeAsync().GetAwaiter().GetResult();
    }
}
