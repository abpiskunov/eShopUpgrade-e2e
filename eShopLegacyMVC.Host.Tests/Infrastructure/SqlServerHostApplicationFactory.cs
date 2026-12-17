using System;
using eShopLegacyMVC.Host.Tests.Session;
using eShopLegacyMVC.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal sealed class SqlServerHostApplicationFactory : HostApplicationFactoryBase
{
    private readonly string _connectionString;

    public SqlServerHostApplicationFactory(string connectionString)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        EnsureHostTestInfrastructure();

        builder.ConfigureAppConfiguration((_, config) =>
        {
            var overrides = CreateCommonConfigurationOverrides();
            overrides["Catalog:UseMockData"] = "true";
            overrides["Catalog:UseCustomizationData"] = "false";
            overrides["Catalog:Queue:ConnectionString"] = "Endpoint=sb://localhost/;SharedAccessKeyName=Test;SharedAccessKey=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
            overrides["Catalog:Queue:QueueName"] = "eshop-catalog-hosttests";
            overrides["ConnectionStrings:IdentityDBContext"] = _connectionString;
            config.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            ConfigureSqlIdentity(services);
            ConfigureHostTestServices(services);
        });
    }

    private void ConfigureSqlIdentity(IServiceCollection services)
    {
        services.RemoveAll(typeof(DbContextOptions<LegacyIdentityDbContext>));
        services.RemoveAll(typeof(LegacyIdentityDbContext));
        services.RemoveAll(typeof(IConfigureOptions<DbContextOptions<LegacyIdentityDbContext>>));

        services.AddDbContext<LegacyIdentityDbContext>(options =>
        {
            options.UseSqlServer(_connectionString, sql => sql.EnableRetryOnFailure());
        });

        services.PostConfigure<SecurityStampValidatorOptions>(options =>
        {
            options.ValidationInterval = TimeSpan.Zero;
        });

        using var scope = services.BuildServiceProvider().CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LegacyIdentityDbContext>();
        db.Database.EnsureCreated();
    }

    protected override SqlServerTestDatabase CreateSessionDatabase() =>
        new(databasePrefix: "eshop_session_identity", requireLease: false, baseConnectionString: _connectionString);
}
