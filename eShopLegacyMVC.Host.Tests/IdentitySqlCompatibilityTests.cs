using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests;

[TestClass]
[DoNotParallelize]
public sealed class IdentitySqlCompatibilityTests
{
    private const string InstanceName = "eShopIdentity";
    private static bool _localDbReady;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("SqlLocalDB is only supported on Windows.");
        }

        LocalDbUtility.EnsureInstalled();
        LocalDbUtility.EnsureInstance(InstanceName);
        _localDbReady = true;
    }

    [TestMethod]
    public async Task CoreAuthenticatesLegacyCredentialsWithoutChangingHash()
    {
        SkipIfUnsupported();
        await using var database = IdentitySqlDatabase.Create(InstanceName);

        var password = "Passw0rd!";
        var legacyHash = LegacyPasswordHasher.Hash(password);
        var userId = Guid.NewGuid().ToString("N");
        await database.InsertUserAsync(userId, "legacy@example.com", legacyHash, Guid.NewGuid().ToString("N"), new[] { "Admin" });
        var schemaBefore = await database.GetSchemaFingerprintAsync();

        using var factory = new SqlServerHostApplicationFactory(database.ConnectionString);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var loginResponse = await PostLoginAsync(client, "legacy@example.com", password);

        Assert.AreEqual(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.AreEqual("/Catalog/Index", loginResponse.Headers.Location?.OriginalString, true, CultureInfo.InvariantCulture);

        var schemaAfter = await database.GetSchemaFingerprintAsync();
        Assert.AreEqual(schemaBefore, schemaAfter, "Core host must not alter the schema.");

        var hashAfter = await database.GetPasswordHashAsync(userId);
        Assert.AreEqual(legacyHash, hashAfter, "Core login must not rehash legacy credentials automatically.");
        var roles = await database.GetUserRolesAsync(userId);
        CollectionAssert.Contains((System.Collections.ICollection)roles, "Admin");
    }

    [TestMethod]
    public async Task LegacyVerifierAcceptsCoreGeneratedHashes()
    {
        SkipIfUnsupported();
        await using var database = IdentitySqlDatabase.Create(InstanceName);

        using var factory = new SqlServerHostApplicationFactory(database.ConnectionString);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/Account/Register");
        var password = "Passw0rd!";
        var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = "coreuser@example.com",
            ["Password"] = password,
            ["ConfirmPassword"] = password
        }));

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        await LegacyIdentityVerifierRunner.VerifyLegacyPasswordAsync(database.ConnectionString, "coreuser@example.com", password);
    }

    [TestMethod]
    public async Task SchemaMetadataRemainsStableDuringCoreWrites()
    {
        SkipIfUnsupported();
        await using var database = IdentitySqlDatabase.Create(InstanceName);
        var baseline = await database.GetSchemaFingerprintAsync();

        using var factory = new SqlServerHostApplicationFactory(database.ConnectionString);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/Account/Register");
        var password = "Passw0rd!";
        var registerResponse = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = "schema@example.com",
            ["Password"] = password,
            ["ConfirmPassword"] = password
        }));
        Assert.AreEqual(HttpStatusCode.Redirect, registerResponse.StatusCode);

        var loginResponse = await PostLoginAsync(client, "schema@example.com", password);
        Assert.AreEqual(HttpStatusCode.Redirect, loginResponse.StatusCode);

        var metadata = await database.GetSchemaFingerprintAsync();
        Assert.AreEqual(baseline, metadata, "Schema metadata diverged after Core DML operations.");
    }

    [TestMethod]
    public async Task SchemaFixtureMatchesLegacySnapshot()
    {
        SkipIfUnsupported();
        var referencePath = Path.Combine(
            GetRepoRoot(),
            ".github",
            "upgrades",
            "scenarios",
            "dotnet-version-upgrade",
            "by-task",
            "tsk-01ma090x6bj388x3vdfxdr5494",
            "identity-schema-fingerprint.txt");
        if (!File.Exists(referencePath))
        {
            Assert.Inconclusive("Legacy schema fingerprint not captured.");
        }

        var reference = NormalizeLineEndings(await File.ReadAllTextAsync(referencePath));

        await using var database = IdentitySqlDatabase.Create(InstanceName);
        var actual = NormalizeLineEndings(await database.GetSchemaFingerprintAsync());

        Assert.AreEqual(reference, actual, "Fixture schema diverged from captured legacy snapshot.");
    }

    private static void SkipIfUnsupported()
    {
        if (!_localDbReady)
        {
            Assert.Inconclusive("SqlLocalDB is not available in this environment.");
        }
    }

    private static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password)
    {
        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/Account/Login");
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = email,
            ["Password"] = password
        }));

        return response;
    }

    private static string NormalizeLineEndings(string value)
    {
        return value.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", Environment.NewLine);
    }

    private static string GetRepoRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    }
}
