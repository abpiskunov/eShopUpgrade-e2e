using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using eShopLegacyMVC.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests;

[TestClass]
public sealed class AuthenticationFlowTests
{
    private static HostApplicationFactory? _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _factory = new HostApplicationFactory();
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        _factory?.Dispose();
    }

    [TestInitialize]
    public async Task TestSetup()
    {
        await ClearIdentityDataAsync();
    }

    [TestMethod]
    public async Task Register_CreatesUserAndSignsIn()
    {
        using var client = CreateClient();
        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/Account/Register");

        var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = "newuser@example.com",
            ["Password"] = "Passw0rd!",
            ["ConfirmPassword"] = "Passw0rd!"
        }));

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/Catalog/Index", GetLocationPath(response.Headers.Location), true, CultureInfo.InvariantCulture);

        using var scope = _factory!.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var created = await userManager.FindByEmailAsync("newuser@example.com");
        Assert.IsNotNull(created);
    }

    [TestMethod]
    public async Task Register_DuplicateEmailShowsValidationError()
    {
        await CreateUserAsync("existing@example.com", "Passw0rd!");

        using var client = CreateClient();
        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/Account/Register");

        var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = "existing@example.com",
            ["Password"] = "Passw0rd!",
            ["ConfirmPassword"] = "Passw0rd!"
        }));

        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(body, "is already taken");
    }

    [TestMethod]
    public async Task Register_RejectsPasswordsThatViolatePolicy()
    {
        using var client = CreateClient();
        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/Account/Register");

        var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = "policy@example.com",
            ["Password"] = "nocaps1",
            ["ConfirmPassword"] = "nocaps1"
        }));

        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(body, "Passwords must have at least one uppercase");
    }

    [TestMethod]
    public async Task Login_SucceedsWithLocalReturnUrl()
    {
        await CreateUserAsync("login@example.com", "Passw0rd!");

        using var client = CreateClient();
        var response = await PostLoginAsync(client, "login@example.com", "Passw0rd!", "/UserInfo/Index");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/UserInfo/Index", GetLocationPath(response.Headers.Location), true, CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public async Task Login_RejectsNonLocalReturnUrl()
    {
        await CreateUserAsync("safe@example.com", "Passw0rd!");

        using var client = CreateClient();
        var response = await PostLoginAsync(client, "safe@example.com", "Passw0rd!", "https://malicious.example.com");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/Catalog/Index", GetLocationPath(response.Headers.Location), true, CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public async Task Login_ReturnsLockoutViewWhenUserLocked()
    {
        await CreateUserAsync("locked@example.com", "Passw0rd!", lockedOut: true);

        using var client = CreateClient();
        var response = await PostLoginAsync(client, "locked@example.com", "Passw0rd!");

        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(body, "Locked out");
    }

    [TestMethod]
    public async Task Login_RememberMeIssuesPersistentCookie()
    {
        await CreateUserAsync("remember@example.com", "Passw0rd!");

        using var client = CreateClient();
        var response = await PostLoginAsync(client, "remember@example.com", "Passw0rd!", rememberMe: true);

        Assert.IsTrue(response.Headers.TryGetValues("Set-Cookie", out var headerValues));
        var authCookie = headerValues!.FirstOrDefault(value => value.StartsWith(".eShopLegacyMVC.Auth", StringComparison.OrdinalIgnoreCase));
        Assert.IsNotNull(authCookie);
        StringAssert.Contains(authCookie!, "expires=");
    }

    [TestMethod]
    public async Task Login_InvalidCredentialsReturnError()
    {
        await CreateUserAsync("invalid@example.com", "Passw0rd!");

        using var client = CreateClient();
        var response = await PostLoginAsync(client, "invalid@example.com", "WrongPass!");

        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(body, "Invalid login attempt.");
    }

    [TestMethod]
    public async Task UserInfo_RequiresAuthentication()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/UserInfo/Index");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/Account/Login?returnUrl=%2FUserInfo%2FIndex", GetLocationPath(response.Headers.Location), true, CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public async Task UserInfo_ShowsClaimsForAuthenticatedUser()
    {
        await CreateUserAsync("claims@example.com", "Passw0rd!");

        using var client = CreateClient();
        var loginResponse = await PostLoginAsync(client, "claims@example.com", "Passw0rd!");
        Assert.AreEqual(HttpStatusCode.Redirect, loginResponse.StatusCode);

        var response = await client.GetAsync("/UserInfo/Index");
        var body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(body, "claims@example.com");
        StringAssert.Contains(body, "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name");
    }

    [TestMethod]
    public async Task LogOff_RevokesAuthenticationCookie()
    {
        await CreateUserAsync("logoff@example.com", "Passw0rd!");

        using var client = CreateClient();
        var loginResponse = await PostLoginAsync(client, "logoff@example.com", "Passw0rd!");
        Assert.AreEqual(HttpStatusCode.Redirect, loginResponse.StatusCode);

        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/Account/Login");
        var logoffResponse = await client.PostAsync("/Account/LogOff", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        }));

        Assert.AreEqual(HttpStatusCode.Redirect, logoffResponse.StatusCode);
        Assert.AreEqual("/Catalog/Index", GetLocationPath(logoffResponse.Headers.Location), true, CultureInfo.InvariantCulture);

        var subsequent = await client.GetAsync("/UserInfo/Index");
        Assert.AreEqual(HttpStatusCode.Redirect, subsequent.StatusCode);
        Assert.AreEqual("/Account/Login?returnUrl=%2FUserInfo%2FIndex", GetLocationPath(subsequent.Headers.Location), true, CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public async Task SecurityStampChange_RejectsExistingCookie()
    {
        await CreateUserAsync("stamp@example.com", "Passw0rd!");

        using var client = CreateClient();
        var loginResponse = await PostLoginAsync(client, "stamp@example.com", "Passw0rd!");
        Assert.AreEqual(HttpStatusCode.Redirect, loginResponse.StatusCode);

        using (var scope = _factory!.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByEmailAsync("stamp@example.com");
            Assert.IsNotNull(user);
            await userManager.UpdateSecurityStampAsync(user!);
        }

        var response = await client.GetAsync("/UserInfo/Index");
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/Account/Login?returnUrl=%2FUserInfo%2FIndex", GetLocationPath(response.Headers.Location), true, CultureInfo.InvariantCulture);
    }

    private static HttpClient CreateClient(bool allowRedirect = false)
    {
        var options = new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = allowRedirect,
            HandleCookies = true
        };

        return _factory!.CreateClient(options);
    }

    private static async Task ClearIdentityDataAsync()
    {
        using var scope = _factory!.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<LegacyIdentityDbContext>();

        context.UserClaims.RemoveRange(context.UserClaims);
        context.UserLogins.RemoveRange(context.UserLogins);
        context.UserRoles.RemoveRange(context.UserRoles);
        context.Roles.RemoveRange(context.Roles);
        context.Users.RemoveRange(context.Users);
        await context.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> CreateUserAsync(string email, string password, bool lockedOut = false)
    {
        using var scope = _factory!.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            await userManager.DeleteAsync(existing);
        }

        var user = new ApplicationUser { UserName = email, Email = email };
        var result = await userManager.CreateAsync(user, password);
        Assert.IsTrue(result.Succeeded, string.Join(";", result.Errors.Select(error => error.Description)));

        if (lockedOut)
        {
            await userManager.SetLockoutEnabledAsync(user, true);
            await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(5));
        }

        return user;
    }

    private static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password, string? returnUrl = null, bool rememberMe = false)
    {
        var pathBuilder = new StringBuilder("/Account/Login");
        if (!string.IsNullOrEmpty(returnUrl))
        {
            pathBuilder.Append("?returnUrl=").Append(Uri.EscapeDataString(returnUrl));
        }

        var path = pathBuilder.ToString();
        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, path);

        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = email,
            ["Password"] = password
        };

        if (rememberMe)
        {
            form["RememberMe"] = "true";
        }

        return await client.PostAsync(path, new FormUrlEncodedContent(form));
    }

    private static string? GetLocationPath(Uri? location)
    {
        if (location is null)
        {
            return null;
        }

        return location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
    }
}
