using System;
using System.Collections.Generic;
using eShopLegacyMVC.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal sealed class SqlServerHostApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public SqlServerHostApplicationFactory(string connectionString)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var overrides = new Dictionary<string, string?>
            {
                ["ConnectionStrings:IdentityDBContext"] = _connectionString
            };
            config.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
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
        });
    }
}
