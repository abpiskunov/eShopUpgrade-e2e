using System;
using System.Linq;
using eShopLegacyMVC.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace eShopLegacyMVC.Host.Tests;

internal sealed class HostApplicationFactory : WebApplicationFactory<Program>
{
    private SqliteConnection? _connection;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<LegacyIdentityDbContext>));
            services.RemoveAll(typeof(LegacyIdentityDbContext));
            services.RemoveAll(typeof(IConfigureOptions<DbContextOptions<LegacyIdentityDbContext>>));

            var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            _connection = connection;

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
            _connection?.Dispose();
        }
    }
}
