using System;
using System.Threading.Tasks;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SqlServerTestDatabase : IAsyncDisposable, IDisposable
{
    private readonly MsSqlTestcontainer _container;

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

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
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
