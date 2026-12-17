using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using eShopLegacy.Common.Storage;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Diagnostics;
using eShopLegacyMVC.Host.Tests.Session;
using eShopLegacyMVC.Host.Tests.Storage.Infrastructure;
using eShopLegacyMVC.Session;
using eShopLegacyMVC.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Session;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal abstract class HostApplicationFactoryBase : WebApplicationFactory<Program>
{
    protected const string SessionSchemaName = "dbo";
    protected const string SessionTableName = "CacheData";

    private const string FallbackSessionConnectionString = "Server=(local);Database=eshop_hosttests_fallback;Trusted_Connection=True;";

    private SqlServerTestDatabase? _sessionDatabase;
    private IBlobStorageTestEnvironment? _blobEnvironment;
    private string? _keyDirectory;
    private string? _sessionPrerequisiteMessage;
    private bool _sessionInfrastructureEvaluated;
    protected bool AutoInitializeSqlSessionInfrastructure { get; set; } = true;

    protected void EnsureHostTestInfrastructure()
    {
        if (AutoInitializeSqlSessionInfrastructure)
        {
            EnsureSessionInfrastructure();
        }

        _blobEnvironment ??= CreateBlobStorageEnvironment();

        if (string.IsNullOrWhiteSpace(_keyDirectory))
        {
            var directory = Path.Combine(Path.GetTempPath(), $"eshop-hosttests-keys-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            _keyDirectory = directory;
        }
    }

    protected IDictionary<string, string?> CreateCommonConfigurationOverrides()
    {
        EnsureHostTestInfrastructure();

        return new Dictionary<string, string?>
        {
            ["Session:Cache:ConnectionString"] = _sessionDatabase?.ConnectionString ?? FallbackSessionConnectionString,
            ["Session:Cache:SchemaName"] = SessionSchemaName,
            ["Session:Cache:TableName"] = SessionTableName,
            ["Session:Cache:ExpiredItemsDeletionIntervalSeconds"] = "300",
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

    protected void ConfigureHostTestServices(IServiceCollection services, bool includeStorage = true, bool includeSession = true)
    {
        services.TryAddSingleton<TestRequestExceptionRecorder>();
        services.TryAddSingleton<IRequestExceptionRecorder>(sp => sp.GetRequiredService<TestRequestExceptionRecorder>());

        if (includeStorage)
        {
            ConfigureStorage(services);
        }

        if (includeSession)
        {
            ConfigureSession(services);
        }
    }

    protected IBlobStorageTestEnvironment BlobStorageEnvironment
    {
        get
        {
            EnsureHostTestInfrastructure();
            return _blobEnvironment!;
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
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

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        return base.CreateHost(builder);
    }

    protected virtual IBlobStorageTestEnvironment CreateBlobStorageEnvironment() =>
        new TestBlobStorageEnvironment();

    protected void ConfigureStorage(IServiceCollection services)
    {
        services.RemoveAll(typeof(IDocumentStorage));
        services.RemoveAll(typeof(IPictureStorage));
        services.RemoveAll(typeof(ICatalogService));

        services.AddSingleton<IDocumentStorage>(_ => _blobEnvironment!.DocumentStorage);
        services.AddSingleton<IPictureStorage>(_ => _blobEnvironment!.PictureStorage);
        services.AddSingleton<ICatalogService, CatalogServiceMock>();
        RemoveHostedService<CatalogInitializationHostedService>(services);
    }

    protected void ConfigureSession(IServiceCollection services)
    {
        services.RemoveAll(typeof(IDistributedCache));
        services.RemoveAll(typeof(ISessionStore));
        services.RemoveAll(typeof(IConfigureOptions<SqlServerSessionOptions>));
        services.RemoveAll(typeof(SqlServerSessionOptions));

        if (_sessionDatabase is null)
        {
            ConfigureInMemorySession(services);
            return;
        }

        services.AddSqlServerSessionModule(options =>
        {
            options.Cache.ConnectionString = _sessionDatabase.ConnectionString;
            options.Cache.SchemaName = SessionSchemaName;
            options.Cache.TableName = SessionTableName;
            options.Cache.ExpiredItemsDeletionInterval = TimeSpan.FromMinutes(5);

            options.CookieName = ".eShopLegacy.HostTests.Session";
            options.CookieHttpOnly = true;
            options.CookieSecurePolicy = CookieSecurePolicy.None;
            options.SameSite = SameSiteMode.Lax;
            options.IdleTimeout = TimeSpan.FromMinutes(20);
        });
    }

    protected virtual SqlServerTestDatabase CreateSessionDatabase() => new();

    protected void RequireSqlSessionInfrastructure()
    {
        EnsureSessionInfrastructure();
        if (_sessionDatabase is null)
        {
            Assert.Inconclusive(_sessionPrerequisiteMessage ??
                                "Set ESHOP_SESSION_TEST_SQL_CONNECTION_STRING and ESHOP_TEST_RESOURCE_LEASE to run SQL-backed host regressions.");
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

    private void ConfigureInMemorySession(IServiceCollection services)
    {
        services.AddDistributedMemoryCache();
        services.AddSession(options =>
        {
            options.Cookie.Name = ".eShopLegacy.HostTests.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.None;
            options.IdleTimeout = TimeSpan.FromMinutes(20);
            options.IOTimeout = TimeSpan.FromSeconds(30);
        });

        services.TryAddSingleton<IMachineNameProvider, MachineNameProvider>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ISessionStateManager, SessionStateManager>();
    }

    private void EnsureSessionInfrastructure()
    {
        if (_sessionInfrastructureEvaluated)
        {
            return;
        }

        _sessionInfrastructureEvaluated = true;

        try
        {
            _sessionDatabase = CreateSessionDatabase();
            _sessionDatabase.InitializeAsync().GetAwaiter().GetResult();
            var tableManager = new SqlServerCacheTableManager();
            tableManager.CreateAsync(_sessionDatabase.ConnectionString, SessionSchemaName, SessionTableName)
                        .GetAwaiter().GetResult();
            _sessionPrerequisiteMessage = null;
        }
        catch (Exception ex) when (IsMissingSessionPrerequisite(ex))
        {
            _sessionDatabase = null;
            _sessionPrerequisiteMessage = ex.Message;
        }
    }

    private static bool IsMissingSessionPrerequisite(Exception ex)
    {
        if (ex is AssertInconclusiveException)
        {
            return true;
        }

        if (ex is InvalidOperationException invalid &&
            invalid.Message.IndexOf("ESHOP_", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        return false;
    }
}
