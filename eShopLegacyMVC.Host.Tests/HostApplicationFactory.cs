using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using eShopLegacy.Common.Storage;
using eShopLegacyMVC.Identity;
using eShopLegacyMVC.Host.Tests.Session;
using eShopLegacyMVC.Host.Tests.Storage.Infrastructure;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace eShopLegacyMVC.Host.Tests;

internal sealed class HostApplicationFactory : WebApplicationFactory<Program>
{
    private const string SessionSchemaName = "dbo";
    private const string SessionTableName = "CacheData";

    private SqliteConnection? _identityConnection;
    private SqlServerTestDatabase? _sessionDatabase;
    private TestBlobStorageEnvironment? _blobEnvironment;
    private string? _keyDirectory;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        EnsureTestInfrastructure();

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(CreateConfigurationOverrides());
        });

        builder.ConfigureServices(services =>
        {
            ConfigureIdentity(services);
            ConfigureStorage(services);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        return base.CreateHost(builder);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _identityConnection?.Dispose();
            _identityConnection = null;

            if (_sessionDatabase is not null)
            {
                _sessionDatabase.DisposeAsync().AsTask().GetAwaiter().GetResult();
                _sessionDatabase = null;
            }

            _blobEnvironment?.Dispose();
            _blobEnvironment = null;

            if (!string.IsNullOrWhiteSpace(_keyDirectory) && Directory.Exists(_keyDirectory))
            {
                Directory.Delete(_keyDirectory, recursive: true);
                _keyDirectory = null;
            }
        }
    }

    private void ConfigureIdentity(IServiceCollection services)
    {
        services.RemoveAll(typeof(DbContextOptions<LegacyIdentityDbContext>));
        services.RemoveAll(typeof(LegacyIdentityDbContext));
        services.RemoveAll(typeof(IConfigureOptions<DbContextOptions<LegacyIdentityDbContext>>));

        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        _identityConnection = connection;

        services.AddScoped<LegacyIdentityDbContext>(_ =>
        {
            var optionsBuilder = new DbContextOptionsBuilder<LegacyIdentityDbContext>();
            optionsBuilder.UseSqlite(connection);
            return new LegacyIdentityDbContext(optionsBuilder.Options);
        });

        services.PostConfigure<SecurityStampValidatorOptions>(options =>
        {
            options.ValidationInterval = TimeSpan.Zero;
        });

        using var scope = services.BuildServiceProvider().CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LegacyIdentityDbContext>();
        db.Database.EnsureCreated();
    }

    private void ConfigureStorage(IServiceCollection services)
    {
        services.RemoveAll(typeof(IDocumentStorage));
        services.RemoveAll(typeof(IPictureStorage));
        services.RemoveAll(typeof(ICatalogService));

        services.AddSingleton<IDocumentStorage>(_ => _blobEnvironment!.DocumentStorage);
        services.AddSingleton<IPictureStorage>(_ => _blobEnvironment!.PictureStorage);
        services.AddSingleton<ICatalogService, CatalogServiceMock>();
        RemoveHostedService<CatalogInitializationHostedService>(services);
    }

    private void EnsureTestInfrastructure()
    {
        if (_sessionDatabase is null)
        {
            _sessionDatabase = new SqlServerTestDatabase();
            _sessionDatabase.InitializeAsync().GetAwaiter().GetResult();
            var tableManager = new SqlServerCacheTableManager();
            tableManager.CreateAsync(_sessionDatabase.ConnectionString, SessionSchemaName, SessionTableName)
                        .GetAwaiter().GetResult();
        }

        _blobEnvironment ??= new TestBlobStorageEnvironment();

        if (string.IsNullOrWhiteSpace(_keyDirectory))
        {
            var directory = Path.Combine(Path.GetTempPath(), $"eshop-hosttests-keys-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            _keyDirectory = directory;
        }
    }

    private static void RemoveHostedService<THostedService>(IServiceCollection services)
        where THostedService : class, IHostedService
    {
        var descriptor = services.FirstOrDefault(service =>
            service.ServiceType == typeof(IHostedService) &&
            service.ImplementationType == typeof(THostedService));

        if (descriptor != null)
        {
            services.Remove(descriptor);
        }
    }

    private IDictionary<string, string?> CreateConfigurationOverrides()
    {
        return new Dictionary<string, string?>
        {
            ["Catalog:UseMockData"] = "true",
            ["Catalog:UseCustomizationData"] = "false",
            ["Catalog:Queue:ConnectionString"] = "Endpoint=sb://localhost/;SharedAccessKeyName=Test;SharedAccessKey=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=",
            ["Catalog:Queue:QueueName"] = "eshop-catalog-hosttests",
            ["Session:Cache:ConnectionString"] = _sessionDatabase!.ConnectionString,
            ["Session:Cache:SchemaName"] = SessionSchemaName,
            ["Session:Cache:TableName"] = SessionTableName,
            ["Session:Cache:ExpiredItemsDeletionIntervalSeconds"] = "60",
            ["Session:IdleTimeoutMinutes"] = "20",
            ["Session:Cookie:Name"] = ".eShopLegacy.HostTests.Session",
            ["Session:Cookie:HttpOnly"] = "true",
            ["Session:Cookie:SecurePolicy"] = "None",
            ["Session:Cookie:SameSite"] = "Lax",
            ["DataProtection:ApplicationName"] = "eShopLegacyMVC.HostTests",
            ["DataProtection:KeyDirectory"] = _keyDirectory,
            ["Storage:Documents:ConnectionString"] = _blobEnvironment!.ConnectionString,
            ["Storage:Documents:ContainerName"] = _blobEnvironment!.DocumentContainerName,
            ["Storage:Pictures:ConnectionString"] = _blobEnvironment!.ConnectionString,
            ["Storage:Pictures:ContainerName"] = _blobEnvironment!.PictureContainerName
        };
    }
}
