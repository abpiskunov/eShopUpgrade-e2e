using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using eShopLegacyMVC.Session;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Session;

[TestClass]
public sealed class SqlServerSessionTests
{
    private const string SchemaName = "dbo";
    private const string TableName = "CacheData";

    private static SessionTestDirectories? _directories;
    private static SqlServerTestDatabase? _database;
    private static SessionCacheInspector? _cacheInspector;
    private static SqlServerSessionOptions? _baseOptions;

    [ClassInitialize]
    public static async Task ClassInitialize(TestContext _)
    {
        _directories = new SessionTestDirectories();
        _database = new SqlServerTestDatabase();
        await _database.InitializeAsync();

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
        _baseOptions.Cache.ExpiredItemsDeletionInterval = TimeSpan.FromSeconds(5);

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
            if (row.SlidingExpiration is TimeSpan sliding)
            {
                Assert.AreEqual(options.IdleTimeout, sliding);
            }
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
        var updated = await client.SetDemoItemAsync("42", "forty-two");

        Assert.AreEqual("42", updated.DemoInt);
        Assert.AreEqual("forty-two", updated.DemoString);

        var reload = await client.GetSessionPageAsync();
        Assert.AreEqual("42", reload.DemoInt);
        Assert.AreEqual("forty-two", reload.DemoString);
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
        var options = CloneSessionOptions(o => o.IdleTimeout = TimeSpan.FromSeconds(5));
        using var factory = CreateFactory(options, "node-expiration");
        using var client = CreateSessionClient(factory, options);

        var first = await client.GetSessionPageAsync();
        var firstStart = DateTimeOffset.Parse(first.SessionStart, CultureInfo.InvariantCulture);

        await Task.Delay(TimeSpan.FromSeconds(7));

        var second = await client.GetSessionPageAsync();
        var secondStart = DateTimeOffset.Parse(second.SessionStart, CultureInfo.InvariantCulture);

        Assert.IsTrue(secondStart > firstStart);
        Assert.AreEqual("node-expiration", second.MachineName);
    }

    [TestMethod]
    public async Task Session_FailedCacheWriteSurfacesError()
    {
        var options = CloneSessionOptions();
        using var factory = CreateFactory(options, "node-failure");
        using var client = CreateSessionClient(factory, options);

        await client.GetSessionPageAsync();

        await _database!.StopAsync();
        try
        {
            await Assert.ThrowsExceptionAsync<HttpRequestException>(() => client.SetDemoItemAsync("15", "failure"));
        }
        finally
        {
            await _database.StartAsync();
        }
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
    public async Task SessionStateManager_ThrowsWhenStoredValueCorrupted()
    {
        var session = new InMemorySession();
        session.SetRaw("SessionDemoItem", Encoding.UTF8.GetBytes("{ invalid json"));

        var manager = new SessionStateManager(
            NullLogger<SessionStateManager>.Instance,
            new TestMachineNameProvider("test-node"),
            TimeProvider.System);

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => manager.LoadAsync(session, default));
    }

    [TestMethod]
    public async Task SessionStateManager_ThrowsWhenMetadataCorrupted()
    {
        var session = new InMemorySession();
        session.SetRaw("SessionMetadata", Encoding.UTF8.GetBytes("{}"));

        var manager = new SessionStateManager(
            NullLogger<SessionStateManager>.Instance,
            new TestMachineNameProvider("test-node"),
            TimeProvider.System);

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => manager.EnsureMetadataAsync(session, default));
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
            AllowAutoRedirect = false
        });

        var tokens = existingTokens ?? new SessionTokens(options.CookieName, SessionHostApplicationFactory.GetAntiforgeryCookieName());
        return new SessionTestClient(httpClient, tokens);
    }

    private sealed class TestMachineNameProvider : IMachineNameProvider
    {
        private readonly string _value;

        public TestMachineNameProvider(string value) => _value = value;

        public string GetMachineName() => _value;
    }
}
