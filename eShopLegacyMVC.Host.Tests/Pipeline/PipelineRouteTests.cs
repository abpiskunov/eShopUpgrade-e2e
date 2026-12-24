using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Pipeline;

[TestClass]
public sealed class PipelineRouteTests
{
    private static HostApplicationFactory? _factory;
    private static HttpClient? _client;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _factory = new HostApplicationFactory();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }

    [TestMethod]
    public async Task RootRedirectsToCatalogIndex()
    {
        var response = await _client!.GetAsync("/");
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/catalog", response.Headers.Location?.OriginalString);
    }

    [TestMethod]
    public async Task CatalogIndexHonorsLegacyCasingRoute()
    {
        var response = await _client!.GetAsync("/Catalog/Index");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "Catalog manager");
    }

    [TestMethod]
    public async Task ErrorEndpointReturnsSharedView()
    {
        var response = await _client!.GetAsync("/error");
        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "An error occurred while processing your request.");
        StringAssert.Contains(html, "Request ID:");
    }

}

[TestClass]
public sealed class ProductionErrorPipelineTests
{
    [TestMethod]
    public async Task FailingPostReExecutesProductionErrorView()
    {
        using var server = CreateServer();
        using var client = server.GetTestClient();
        using var response = await client.PostAsync("/pipeline-throw", new StringContent(string.Empty));

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "An error occurred while processing your request.");
        StringAssert.Contains(html, "Request ID:");
        Assert.IsFalse(html.Contains("test exception", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ErrorEndpointAcceptsPostWithoutAntiforgeryToken()
    {
        using var server = CreateServer();
        using var client = server.GetTestClient();
        using var response = await client.PostAsync("/error", new StringContent(string.Empty));

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    [TestMethod]
    public async Task NormalPostStillRequiresAntiforgeryToken()
    {
        using var server = CreateServer();
        using var client = server.GetTestClient();
        using var response = await client.PostAsync("/pipeline-guarded", new StringContent(string.Empty));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static IHost CreateServer()
    {
        var builder = new HostBuilder().ConfigureWebHost(web => web
            .UseTestServer()
            .UseEnvironment("Production")
            .UseContentRoot(Path.GetFullPath("../../../../eShopLegacyMVC", AppContext.BaseDirectory))
            .ConfigureServices(services =>
            {
                services.AddLogging();
                services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
                services.AddControllersWithViews(options =>
                    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()))
                    .AddApplicationPart(typeof(eShopLegacyMVC.Controllers.ErrorController).Assembly)
                    .AddApplicationPart(typeof(PipelineGuardedController).Assembly);
            })
            .Configure(app =>
            {
                app.UseExceptionHandler("/error");
                app.Use(async (context, next) =>
                {
                    if (context.Request.Path == "/pipeline-throw")
                    {
                        throw new InvalidOperationException("test exception");
                    }

                    await next();
                });
                app.UseRouting();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapControllers();
                    endpoints.MapControllerRoute("default", "{controller=Catalog}/{action=Index}/{id?}");
                });
            }));

        var host = builder.Build();
        host.Start();
        return host;
    }
}

[Microsoft.AspNetCore.Mvc.Route("pipeline-guarded")]
public sealed class PipelineGuardedController : Microsoft.AspNetCore.Mvc.Controller
{
    [Microsoft.AspNetCore.Mvc.HttpPost]
    public IActionResult Post() => Ok();
}

[TestClass]
public sealed class ProductionEntryPointTests
{
    [TestMethod]
    public async Task SessionConfigurationFailureUsesProductionErrorPipeline()
    {
        using var fixture = new ProductionHostFixture();
        using var factory = fixture.CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/aspnet-session");

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "An error occurred while processing your request.");
        StringAssert.Contains(html, "Request ID:");
        Assert.IsFalse(html.Contains("UnsupportedTestKeyword", StringComparison.Ordinal));

        using var post = await client.PostAsync("/error", new StringContent(string.Empty));
        Assert.AreEqual(HttpStatusCode.InternalServerError, post.StatusCode);
    }

    [TestMethod]
    public void ProtectedKeysRemainReadableAfterCertificateRotationAndHostRestart()
    {
        using var fixture = new ProductionHostFixture();
        string oldPayload;
        using (var original = fixture.CreateFactory())
        {
            oldPayload = original.Services.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("pipeline-rotation").Protect("old payload");
        }

        string newPayload;
        using (var rotated = fixture.CreateFactory(rotated: true))
        {
            var protector = rotated.Services.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("pipeline-rotation");
            Assert.AreEqual("old payload", protector.Unprotect(oldPayload));

            var now = DateTimeOffset.UtcNow;
            rotated.Services.GetRequiredService<IKeyManager>().CreateNewKey(now, now.AddDays(90));
        }

        using (var restarted = fixture.CreateFactory(rotated: true))
        {
            var protector = restarted.Services.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("pipeline-rotation");
            Assert.AreEqual("old payload", protector.Unprotect(oldPayload));
            newPayload = protector.Protect("new payload");
            Assert.AreEqual("new payload", protector.Unprotect(newPayload));
        }

        using (var retired = fixture.CreateFactory(rotated: true, retainPreviousCertificate: false))
        {
            var protector = retired.Services.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("pipeline-rotation");
            Assert.ThrowsException<CryptographicException>(() => protector.Unprotect(oldPayload));
            Assert.AreEqual("new payload", protector.Unprotect(newPayload));
        }

        var keys = Directory.GetFiles(fixture.KeyDirectory, "key-*.xml");
        Assert.AreEqual(2, keys.Length);
        foreach (var key in keys)
        {
            var xml = File.ReadAllText(key);
            StringAssert.Contains(xml, "encryptedSecret");
            Assert.IsFalse(xml.Contains("<masterKey", StringComparison.Ordinal));
        }
    }

    private sealed class ProductionHostFixture : IDisposable
    {
        private readonly string _directory = Path.Combine(
            AppContext.BaseDirectory, $"production-pipeline-{Guid.NewGuid():N}");
        private readonly string _password = Guid.NewGuid().ToString("N");
        private readonly string _originalCertificate;
        private readonly string _nextCertificate;

        public string KeyDirectory => Path.Combine(_directory, "keys");

        public ProductionHostFixture()
        {
            Directory.CreateDirectory(_directory);
            _originalCertificate = Path.Combine(_directory, "original.pfx");
            _nextCertificate = Path.Combine(_directory, "next.pfx");
            CreateCertificate(_originalCertificate);
            CreateCertificate(_nextCertificate);
        }

        public WebApplicationFactory<Program> CreateFactory(bool rotated = false, bool retainPreviousCertificate = true)
        {
            return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.UseSetting("Catalog:UseMockData", "true");
                builder.UseSetting("Catalog:UseCustomizationData", "false");
                builder.UseSetting("Storage:Documents:ConnectionString", "UseDevelopmentStorage=true");
                builder.UseSetting("Storage:Pictures:ConnectionString", "UseDevelopmentStorage=true");
                // Invalid syntax fails locally; this probe never connects to a SQL service.
                builder.UseSetting("Session:Cache:ConnectionString", "UnsupportedTestKeyword=true");
                builder.UseSetting("DataProtection:ApplicationName", "ProductionPipelineTests");
                builder.UseSetting("DataProtection:KeyDirectory", KeyDirectory);
                builder.UseSetting("DataProtection:KeyEncryption:CertificatePath",
                    rotated ? _nextCertificate : _originalCertificate);
                builder.UseSetting("DataProtection:KeyEncryption:CertificatePassword", _password);
                if (rotated && retainPreviousCertificate)
                {
                    builder.UseSetting("DataProtection:KeyEncryption:DecryptionCertificates:0:CertificatePath",
                        _originalCertificate);
                    builder.UseSetting("DataProtection:KeyEncryption:DecryptionCertificates:0:CertificatePassword",
                        _password);
                }
            });
        }

        public void Dispose() => Directory.Delete(_directory, recursive: true);

        private void CreateCertificate(string path)
        {
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=ProductionPipelineTests", rsa,
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(
                DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
            File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, _password));
        }
    }
}
