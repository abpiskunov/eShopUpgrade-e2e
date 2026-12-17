using System;
using System.Collections.Generic;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using eShopLegacyMVC.Host.Tests.Session;
using eShopLegacyMVC.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace eShopLegacyMVC.Host.Tests;

internal sealed class HostApplicationFactory : HostApplicationFactoryBase
{
    private SqliteConnection? _identityConnection;

    public HostApplicationFactory()
    {
        AutoInitializeSqlSessionInfrastructure = false;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        EnsureHostTestInfrastructure();

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var overrides = CreateCommonConfigurationOverrides();
            overrides["Catalog:UseMockData"] = "true";
            overrides["Catalog:UseCustomizationData"] = "false";
            overrides["Catalog:Queue:ConnectionString"] = "Endpoint=sb://localhost/;SharedAccessKeyName=Test;SharedAccessKey=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
            overrides["Catalog:Queue:QueueName"] = "eshop-catalog-hosttests";
            configuration.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            ConfigureIdentity(services);
            ConfigureHostTestServices(services);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _identityConnection?.Dispose();
            _identityConnection = null;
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
}
