using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using eShopLegacyMVC.Session;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Session;

[TestClass]
[DoNotParallelize]
public sealed class SqlServerSessionTests
{
    private const string SchemaName = "dbo";
    private const string TableName = "CacheData";
    private const string CacheWriteFailureTriggerName = "trg_EshopSessionCacheWriteFailure";

    private static SessionTestDirectories? _directories;
    private static SqlServerTestDatabase? _database;
    private static SessionCacheInspector? _cacheInspector;
    private static SqlServerSessionOptions? _baseOptions;

    public TestContext TestContext { get; set; } = null!;

    [ClassInitialize]
    public static async Task ClassInitialize(TestContext _)
    {
        _database = new SqlServerTestDatabase();
        await _database.InitializeAsync();
        _directories = new SessionTestDirectories();

        var tableManager = new SqlServerCacheTableManager();
        await tableManager.CreateAsync(_database.ConnectionString, SchemaName, TableName);

        _baseOptions = new SqlServerSessionOptions
        {
            CookieSecurePolicy = CookieSecurePolicy.None,
            SameSite = SameSiteMode.Lax,
            IdleTimeout = TimeSpan.FromSeconds(30)
        };

        _baseOptions.Cache.ConnectionString = _database.ConnectionString;
        _baseOptions.Cache.SchemaName = SchemaName;
        _baseOptions.Cache.TableName = TableName;
        _baseOptions.Cache.DefaultSlidingExpiration = _baseOptions.IdleTimeout;
        _baseOptions.Cache.ExpiredItemsDeletionInterval = TimeSpan.FromMinutes(5);

        _cacheInspector = new SessionCacheInspector(_database.ConnectionString, SchemaName, TableName);
    }

    [ClassCleanup]
    public static async Task ClassCleanup()
    {
        _directories?.Dispose();
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [TestInitialize]
    public async Task TestInitialize()
    {
        await _database!.EnsureRunningAsync();
        await _cacheInspector!.ClearAsync();
    }

    [TestMethod]
    public async Task Session_ViewModelRendersMetadataAndInitialDemoItem()
    {
        var options = CloneSessionOptions();
        using var factory = CreateFactory(options, "node-view");
        using var client = CreateSessionClient(factory, options);

        var snapshot = await client.GetSessionPageAsync();

        Assert.AreEqual("node-view", snapshot.MachineName);
        Assert.IsTrue(DateTimeOffset.TryParse(snapshot.SessionStart, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _));
        Assert.AreEqual(string.Empty, snapshot.DemoInt);
        Assert.AreEqual(string.Empty, snapshot.DemoString);
        Assert.IsFalse(string.IsNullOrEmpty(client.Tokens.SessionCookie));
        Assert.IsFalse(string.IsNullOrEmpty(client.Tokens.AntiforgeryCookie));
        Assert.IsFalse(string.IsNullOrEmpty(client.Tokens.AntiforgeryField));
    }

    [TestMethod]
    public async Task Session_MetadataPersistsAcrossInstancesAndRequests()
    {
        var options = CloneSessionOptions();

        using var factoryA = CreateFactory(options, "node-a");
        using var clientA = CreateSessionClient(factoryA, options);

        var first = await clientA.GetSessionPageAsync();
        var firstStart = DateTimeOffset.Parse(first.SessionStart, CultureInfo.InvariantCulture);

        var second = await clientA.GetSessionPageAsync();
        var secondStart = DateTimeOffset.Parse(second.SessionStart, CultureInfo.InvariantCulture);
        Assert.AreEqual(first.MachineName, second.MachineName);
        Assert.AreEqual(firstStart, secondStart);

        using var factoryB = CreateFactory(options, "node-b");
        using var clientB = CreateSessionClient(factoryB, options, clientA.Tokens.Clone());
        var third = await clientB.GetSessionPageAsync();
        var thirdStart = DateTimeOffset.Parse(third.SessionStart, CultureInfo.InvariantCulture);

        Assert.AreEqual(first.MachineName, third.MachineName);
        Assert.AreEqual(firstStart, thirdStart);

        var rows = await _cacheInspector!.GetRowsAsync();
        Assert.IsTrue(rows.Count > 0);
        foreach (var row in rows)
        {
            Assert.IsTrue(row.ExpiresAtTime > DateTimeOffset.UtcNow);
            Assert.AreEqual(options.IdleTimeout, row.SlidingExpiration);
            TestContext.WriteLine($"Active SQL row: {row.Id}; expires={row.ExpiresAtTime:O}; sliding={row.SlidingExpiration}");
        }
    }

    [TestMethod]
    public async Task Session_RetainsDemoItemAcrossHostRestart()
    {
        var options = CloneSessionOptions();

        SessionPageSnapshot beforeRestart;
        SessionTokens tokens;
        {
            using var factory = CreateFactory(options, "node-initial");
            using var client = CreateSessionClient(factory, options);

            await client.GetSessionPageAsync();
            await client.SetDemoItemAsync("7", "persisted");
            beforeRestart = await client.GetSessionPageAsync();
            tokens = client.Tokens.Clone();
        }

        using var restartedFactory = CreateFactory(options, "node-restarted");
        using var restartedClient = CreateSessionClient(restartedFactory, options, tokens);
        var afterRestart = await restartedClient.GetSessionPageAsync();

        Assert.AreEqual(beforeRestart.DemoInt, afterRestart.DemoInt);
        Assert.AreEqual(beforeRestart.DemoString, afterRestart.DemoString);
        Assert.AreEqual(beforeRestart.MachineName, afterRestart.MachineName);
        Assert.AreEqual(beforeRestart.SessionStart, afterRestart.SessionStart);
    }

    [TestMethod]
    public async Task Session_DemoItemRoundTripsViaJsonSerialization()
    {
        var options = CloneSessionOptions();
        using var factory = CreateFactory(options, "node-demo");
        using var client = CreateSessionClient(factory, options);

        await client.GetSessionPageAsync();
        const string text = "quotes \" <tag> & non-ASCII \u00e9";
        var updated = await client.SetDemoItemAsync("42", text);

        Assert.AreEqual("42", updated.DemoInt);
        Assert.AreEqual(text, updated.DemoString);

        var reload = await client.GetSessionPageAsync();
        Assert.AreEqual("42", reload.DemoInt);
        Assert.AreEqual(text, reload.DemoString);
    }

    [TestMethod]
    public async Task Session_SeparateClientsRemainIsolated()
    {
        var options = CloneSessionOptions();

        using var factory1 = CreateFactory(options, "node-one");
        using var factory2 = CreateFactory(options, "node-two");

        using var client1 = CreateSessionClient(factory1, options);
        using var client2 = CreateSessionClient(factory2, options);

        await client1.GetSessionPageAsync();
        await client2.GetSessionPageAsync();

        await client1.SetDemoItemAsync("10", "client-one");
        await client2.SetDemoItemAsync("99", "client-two");

        var snapshot1 = await client1.GetSessionPageAsync();
        var snapshot2 = await client2.GetSessionPageAsync();

        Assert.AreEqual("10", snapshot1.DemoInt);
        Assert.AreEqual("99", snapshot2.DemoInt);
        Assert.AreEqual("client-one", snapshot1.DemoString);
        Assert.AreEqual("client-two", snapshot2.DemoString);
        Assert.AreNotEqual(client1.Tokens.SessionCookie, client2.Tokens.SessionCookie);
    }

    [TestMethod]
    public async Task Session_ExpirationIssuesNewMetadata()
    {
        var options = CloneSessionOptions(o =>
        {
            o.IdleTimeout = TimeSpan.FromSeconds(5);
            o.Cache.ExpiredItemsDeletionInterval = TimeSpan.FromHours(1);
        });
        using var factory = CreateFactory(options, "node-expiration");
        using var client = CreateSessionClient(factory, options);

        var first = await client.GetSessionPageAsync();
        await client.SetDemoItemAsync("8", "expires");
        var firstStart = DateTimeOffset.Parse(first.SessionStart, CultureInfo.InvariantCulture);
        var initialRows = await _cacheInspector!.GetRowsAsync();
        Assert.IsTrue(initialRows.Count > 0);
        var initialRow = initialRows.Single();
        Assert.AreEqual(options.IdleTimeout, initialRow.SlidingExpiration);

        await Task.Delay(TimeSpan.FromSeconds(7));

        var expiredRow = (await _cacheInspector.GetRowsAsync()).Single(row => row.Id == initialRow.Id);
        Assert.IsTrue(expiredRow.ExpiresAtTime <= DateTimeOffset.UtcNow, "SQL row must reach expiry before the next request.");
        TestContext.WriteLine($"Expired SQL row: {expiredRow.Id}; expires={expiredRow.ExpiresAtTime:O}");

        var second = await client.GetSessionPageAsync();
        var secondStart = DateTimeOffset.Parse(second.SessionStart, CultureInfo.InvariantCulture);

        Assert.IsTrue(secondStart > firstStart);
        Assert.AreEqual("node-expiration", second.MachineName);
        Assert.AreEqual(string.Empty, second.DemoInt);
        Assert.AreEqual(string.Empty, second.DemoString);

        var rowsAfterRenewal = await _cacheInspector.GetRowsAsync();
        var now = DateTimeOffset.UtcNow;
        var activeRow = rowsAfterRenewal.FirstOrDefault(row => row.ExpiresAtTime > now);
        Assert.IsNotNull(activeRow, "Active cache row not found after renewal.");
        Assert.IsNotNull(activeRow!.SlidingExpiration);
        Assert.AreEqual(options.IdleTimeout, activeRow.SlidingExpiration);
        Assert.IsTrue(activeRow.ExpiresAtTime > initialRow.ExpiresAtTime);
        TestContext.WriteLine($"Renewed SQL row: {activeRow.Id}; expires={activeRow.ExpiresAtTime:O}; sliding={activeRow.SlidingExpiration}");

        var originalRow = rowsAfterRenewal.FirstOrDefault(row => row.Id == initialRow.Id);
        if (originalRow is not null && originalRow.Id != activeRow.Id)
        {
            Assert.IsTrue(originalRow.ExpiresAtTime <= now, "Expired cache row should not remain active.");
        }
    }

    [TestMethod]
    public async Task Session_FailedCacheWriteSurfacesError()
    {
        var options = CloneSessionOptions();
        using var factory = CreateFactory(options, "node-failure");
        using var client = CreateSessionClient(factory, options);

        await client.GetSessionPageAsync();

        await EnableCacheWriteFailureTriggerAsync();
        try
        {
            // SQL loads refresh expiry, but only a payload write is rejected by the trigger.
            var loaded = await client.GetSessionPageAsync();
            Assert.AreEqual("node-failure", loaded.MachineName);
            var exception = await Assert.ThrowsExceptionAsync<SqlException>(() => client.SetDemoItemAsync("15", "failure"));
            StringAssert.Contains(exception.Message, "Simulated cache persistence failure.");
            StringAssert.Contains(exception.StackTrace!, "SaveDemoItemAsync");
        }
        finally
        {
            await DisableCacheWriteFailureTriggerAsync();
        }

        var rows = await _cacheInspector!.GetRowsAsync();
        Assert.IsTrue(rows.Any(row => row.ExpiresAtTime > DateTimeOffset.UtcNow), "Cache rows should remain queryable after failure.");
        var unchanged = await client.GetSessionPageAsync();
        Assert.AreEqual(string.Empty, unchanged.DemoInt);
        Assert.AreEqual(string.Empty, unchanged.DemoString);
    }

    [TestMethod]
    public async Task Session_AntiforgeryMissingTokenRejected()
    {
        var options = CloneSessionOptions();
        using var factory = CreateFactory(options, "node-antiforgery");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var getResponse = await client.GetAsync("/aspnet-session");
        getResponse.EnsureSuccessStatusCode();

        var postContent = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("DemoItem.IntSessionItem", "5"),
            new KeyValuePair<string, string>("DemoItem.StringSessionItem", "unauthorized")
        });

        var postResponse = await client.PostAsync("/aspnet-session", postContent);
        Assert.AreEqual(HttpStatusCode.BadRequest, postResponse.StatusCode);
    }

    [TestMethod]
    public async Task Session_LoadOutageSurfacesError()
    {
        var options = CloneSessionOptions(o => o.Cache.TableName = "UnavailableSessionCache");
        using var factory = CreateFactory(options, "node-outage");
        using var client = CreateSessionClient(factory, options);
        var exception = await Assert.ThrowsExceptionAsync<SqlException>(() => client.GetSessionPageAsync());
        StringAssert.Contains(exception.Message, "UnavailableSessionCache");
    }

    [TestMethod]
    public async Task Session_InvalidPostReturnsViewWithoutChangingStoredItem()
    {
        var options = CloneSessionOptions();
        using var factory = CreateFactory(options, "node-validation");
        using var client = CreateSessionClient(factory, options);
        await client.GetSessionPageAsync();
        await client.SetDemoItemAsync("4", "unchanged");
        var invalid = await client.SetDemoItemAsync("not-a-number", "invalid");
        StringAssert.Contains(invalid.Html, "not-a-number");
        var persisted = await client.GetSessionPageAsync();
        Assert.AreEqual("4", persisted.DemoInt);
        Assert.AreEqual("unchanged", persisted.DemoString);
    }

    private static SqlServerSessionOptions CloneSessionOptions(Action<SqlServerSessionOptions>? configure = null)
    {
        if (_baseOptions is null)
        {
            throw new InvalidOperationException("Session options have not been initialized.");
        }

        var clone = new SqlServerSessionOptions
        {
            CookieName = _baseOptions.CookieName,
            CookieHttpOnly = _baseOptions.CookieHttpOnly,
            CookieSecurePolicy = _baseOptions.CookieSecurePolicy,
            SameSite = _baseOptions.SameSite,
            IdleTimeout = _baseOptions.IdleTimeout
        };

        clone.Cache.ConnectionString = _baseOptions.Cache.ConnectionString;
        clone.Cache.SchemaName = _baseOptions.Cache.SchemaName;
        clone.Cache.TableName = _baseOptions.Cache.TableName;
        clone.Cache.DefaultSlidingExpiration = _baseOptions.Cache.DefaultSlidingExpiration;
        clone.Cache.ExpiredItemsDeletionInterval = _baseOptions.Cache.ExpiredItemsDeletionInterval;

        configure?.Invoke(clone);
        return clone;
    }

    private static SessionHostApplicationFactory CreateFactory(SqlServerSessionOptions options, string machineName)
    {
        return new SessionHostApplicationFactory(options, machineName, _directories!.KeyRingPath);
    }

    private static SessionTestClient CreateSessionClient(SessionHostApplicationFactory factory, SqlServerSessionOptions options, SessionTokens? existingTokens = null)
    {
        var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false
        });

        var tokens = existingTokens ?? new SessionTokens(options.CookieName, SessionHostApplicationFactory.GetAntiforgeryCookieName());
        var exceptionRecorder = factory.Services.GetRequiredService<TestRequestExceptionRecorder>();
        return new SessionTestClient(httpClient, tokens, exceptionRecorder);
    }

    private static async Task EnableCacheWriteFailureTriggerAsync()
    {
        await DisableCacheWriteFailureTriggerAsync();
        await _database!.ExecuteAsync($"""
CREATE TRIGGER [{SchemaName}].[{CacheWriteFailureTriggerName}]
ON [{SchemaName}].[{TableName}]
AFTER INSERT, UPDATE
AS
BEGIN
    IF UPDATE([Value])
    BEGIN
        RAISERROR('Simulated cache persistence failure.', 16, 1);
        ROLLBACK TRANSACTION;
    END
END
""");
    }

    private static Task DisableCacheWriteFailureTriggerAsync()
    {
        return _database!.ExecuteAsync($"""
            IF OBJECT_ID(N'[{SchemaName}].[{CacheWriteFailureTriggerName}]', 'TR') IS NOT NULL
                DROP TRIGGER [{SchemaName}].[{CacheWriteFailureTriggerName}];
            """);
    }

}
