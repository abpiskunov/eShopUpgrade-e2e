using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using AngleSharp.Html.Parser;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Messaging;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using eShopLegacyMVC.Host.Tests.Session;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using eShopLegacyMVC.ViewModel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Catalog;

[TestClass]
public sealed class CatalogIntegrationTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task Catalog_EditPost_UpdatesItemAndRedirectsToIndex()
    {
        using var factory = new CatalogHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        const int itemId = 1;
        var (token, _) = await AntiforgeryTokenExtractor.FetchAsync(client, $"/catalog/edit/{itemId}");

        var form = CatalogFormData.BuildEditForm(token, itemId, name: "Updated Hoodie");
        var response = await client.PostAsync($"/catalog/edit/{itemId}", new FormUrlEncodedContent(form));

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/catalog/index", response.Headers.Location?.OriginalString);

        var details = await client.GetAsync($"/catalog/details/{itemId}");
        details.EnsureSuccessStatusCode();
        var html = await details.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "Updated Hoodie");
    }

    [TestMethod]
    public async Task Catalog_EditPost_InvalidModelRerendersSelectionsAndDoesNotMutate()
    {
        using var factory = new CatalogHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        const int itemId = 1;
        var (token, _) = await AntiforgeryTokenExtractor.FetchAsync(client, $"/catalog/edit/{itemId}");

        var form = CatalogFormData.BuildEditForm(token, itemId, name: string.Empty);
        var response = await client.PostAsync($"/catalog/edit/{itemId}", new FormUrlEncodedContent(form));
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();

        Assert.IsTrue(HtmlAssertions.OptionSelected(html, "CatalogBrandId", "2"), "Brand selection was not repopulated.");
        Assert.IsTrue(HtmlAssertions.OptionSelected(html, "CatalogTypeId", "2"), "Type selection was not repopulated.");

        var details = await client.GetAsync($"/catalog/details/{itemId}");
        details.EnsureSuccessStatusCode();
        var detailsHtml = await details.Content.ReadAsStringAsync();
        StringAssert.Contains(detailsHtml, ".NET Bot Black Hoodie");
    }

    [TestMethod]
    public async Task FilesController_ReturnsEmptyArrayWhenNoBrands()
    {
        using var factory = new CatalogHostApplicationFactory(
            configureServices: services =>
            {
                services.RemoveAll<ICatalogService>();
                services.AddSingleton<ICatalogService>(new EmptyCatalogService());
            });

        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/files");
        response.EnsureSuccessStatusCode();

        Assert.AreEqual("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        var payload = await response.Content.ReadAsStringAsync();
        Assert.AreEqual("[]", payload);
        Assert.AreEqual("v1", response.Headers.GetValues("X-eShopLegacy-BrandExport-Version").Single());
    }

    [TestMethod]
    public async Task FilesController_V1AliasMatchesRootContract()
    {
        using var factory = new CatalogHostApplicationFactory(
            configureServices: services =>
            {
                services.RemoveAll<ICatalogService>();
                services.AddSingleton<ICatalogService>(new EmptyCatalogService());
            });

        using var client = factory.CreateClient();
        var rootResponse = await client.GetAsync("/api/files");
        rootResponse.EnsureSuccessStatusCode();
        var aliasResponse = await client.GetAsync("/api/v1/files");
        aliasResponse.EnsureSuccessStatusCode();

        Assert.AreEqual(
            await rootResponse.Content.ReadAsStringAsync(),
            await aliasResponse.Content.ReadAsStringAsync(),
            "Versioned alias must match legacy contract byte-for-byte.");
        Assert.AreEqual("v1", aliasResponse.Headers.GetValues("X-eShopLegacy-BrandExport-Version").Single());
    }

    [TestMethod]
    public async Task Catalog_Create_PublishesPersistedItemSnapshot()
    {
        var databaseName = $"catalog-tests-{Guid.NewGuid():N}";
        var sequenceSource = new InMemoryCatalogSequenceValueSource();

        using var factory = new CatalogHostApplicationFactory(
            configureModule: options =>
            {
                options.UseMockData = true;
            },
            configureServices: services =>
            {
                services.RemoveAll<ICatalogService>();

                services.AddSingleton(sequenceSource);
                services.AddSingleton<DbContextOptions<CatalogDbContext>>(_ =>
                {
                    var builder = new DbContextOptionsBuilder<CatalogDbContext>()
                        .UseInMemoryDatabase(databaseName);
                    return builder.Options;
                });
                services.AddScoped(provider =>
                {
                    var options = provider.GetRequiredService<DbContextOptions<CatalogDbContext>>();
                    var context = new CatalogDbContext(options);
                    var source = provider.GetRequiredService<InMemoryCatalogSequenceValueSource>();
                    CatalogSequenceValueSourceRegistry.Set(context, source);
                    return context;
                });

                services.AddScoped<ICatalogService, CatalogService>();
                services.AddSingleton<PersistedCatalogItemQueuePublisher>();
                services.AddSingleton<ICatalogItemQueuePublisher>(sp =>
                    sp.GetRequiredService<PersistedCatalogItemQueuePublisher>());
            });

        var queuePublisher = factory.Services.GetRequiredService<PersistedCatalogItemQueuePublisher>();
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            context.CatalogBrands.Add(new CatalogBrand { Id = 2, Brand = "Test Brand" });
            context.CatalogTypes.Add(new CatalogType { Id = 2, Type = "Test Type" });
            context.SaveChanges();
        }

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var (token, _) = await AntiforgeryTokenExtractor.FetchAsync(client, "/catalog/create");
        var form = CatalogFormData.BuildCreateForm(token, name: "Queue-Test Item", description: "Persist before publish", pictureFileName: "queue.png");
        var response = await client.PostAsync("/catalog/create", new FormUrlEncodedContent(form));

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/catalog/index", response.Headers.Location?.OriginalString);

        Assert.AreEqual(1, queuePublisher.PublishedItems.Count);
        var published = queuePublisher.PublishedItems.Single();
        Assert.IsTrue(published.Id > 0, "Catalog item ID was not generated.");
        Assert.AreEqual("Queue-Test Item", published.Name);
        Assert.AreEqual("Persist before publish", published.Description);
        Assert.AreEqual(17.99m, published.Price);
        Assert.AreEqual(2, published.CatalogBrandId);
        Assert.AreEqual(2, published.CatalogTypeId);
        Assert.AreEqual("queue.png", published.PictureFileName);

        using var verificationScope = factory.Services.CreateScope();
        var verificationContext = verificationScope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var persisted = verificationContext.CatalogItems.Single(ci => ci.Id == published.Id);
        Assert.AreEqual(persisted.Name, published.Name);
        Assert.AreEqual(persisted.Description, published.Description);
        Assert.AreEqual(persisted.Price, published.Price);
        Assert.AreEqual(persisted.CatalogBrandId, published.CatalogBrandId);
        Assert.AreEqual(persisted.CatalogTypeId, published.CatalogTypeId);
        Assert.AreEqual(persisted.PictureFileName, published.PictureFileName);
    }

    [TestMethod]
    [TestCategory("Integration")]
    public async Task Catalog_Create_WithRealProviders_PublishesAndPersists()
    {
        var serviceBus = HostIntegrationEnvironment.RequireServiceBus();
        await using var catalogDatabase = new SqlServerTestDatabase("eshop_catalog");
        await PrepareCatalogDatabaseAsync(catalogDatabase);
        Log($"[Catalog_Create_WithRealProviders_PublishesAndPersists] lease={serviceBus.LeaseId}, queue={serviceBus.QueueName}");

        await using var client = new ServiceBusClient(serviceBus.ConnectionString);
        await using var receiver = client.CreateReceiver(serviceBus.QueueName, new ServiceBusReceiverOptions
        {
            ReceiveMode = ServiceBusReceiveMode.PeekLock
        });

        using var factory = new RealCatalogHostApplicationFactory(catalogDatabase.ConnectionString, serviceBus);
        using var hostClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var (token, _) = await AntiforgeryTokenExtractor.FetchAsync(hostClient, "/catalog/create");
        var uniqueMarker = $"real-{serviceBus.LeaseId}-{Guid.NewGuid():N}";
        var form = CatalogFormData.BuildCreateForm(token, uniqueMarker, "real provider run", pictureFileName: $"{uniqueMarker}.png");
        var expectedDescription = form["Description"];
        var expectedPrice = decimal.Parse(form["Price"], CultureInfo.InvariantCulture);
        var expectedBrandId = int.Parse(form["CatalogBrandId"], CultureInfo.InvariantCulture);
        var expectedTypeId = int.Parse(form["CatalogTypeId"], CultureInfo.InvariantCulture);
        var expectedPictureFileName = form["PictureFileName"];
        var response = await hostClient.PostAsync("/catalog/create", new FormUrlEncodedContent(form));
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        using var publishCts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var received = await ReceiveForLeaseAsync(receiver, serviceBus.LeaseId, uniqueMarker, publishCts.Token);
        Assert.IsNotNull(received, "Expected Service Bus to contain the new catalog item snapshot.");
        object? cleanupCatalogItemId = null;
        try
        {
            Assert.AreEqual(CatalogItemQueueOptions.DefaultSubject, received!.Subject, "Unexpected queue subject.");
            Assert.AreEqual("application/json", received.ContentType, true, CultureInfo.InvariantCulture);
            using var document = JsonDocument.Parse(received!.Body);
            var payload = document.RootElement;
            Assert.AreEqual(uniqueMarker, payload.GetProperty("Name").GetString());
            Assert.AreEqual(expectedDescription, payload.GetProperty("Description").GetString(), "Queue payload Description diverged from submitted form.");
            Assert.AreEqual(expectedPrice, payload.GetProperty("Price").GetDecimal(), "Queue payload Price diverged from submitted form.");
            Assert.AreEqual(expectedBrandId, payload.GetProperty("CatalogBrandId").GetInt32(), "Queue payload CatalogBrandId diverged from submitted form.");
            Assert.AreEqual(expectedTypeId, payload.GetProperty("CatalogTypeId").GetInt32(), "Queue payload CatalogTypeId diverged from submitted form.");
            Assert.AreEqual(expectedPictureFileName, payload.GetProperty("PictureFileName").GetString(), "Queue payload PictureFileName diverged from submitted form.");
            var persistedId = payload.GetProperty("Id").GetInt32();
            Assert.IsTrue(received.ApplicationProperties.TryGetValue("catalogItemId", out var catalogItemId), "Missing catalogItemId application property.");
            cleanupCatalogItemId = catalogItemId;
            Assert.AreEqual(persistedId, Convert.ToInt32(catalogItemId, CultureInfo.InvariantCulture), "catalogItemId property did not match SQL record.");

            var dbOptions = new DbContextOptionsBuilder<CatalogDbContext>()
                .UseSqlServer(catalogDatabase.ConnectionString)
                .Options;
            await using var context = new CatalogDbContext(dbOptions);
            var persisted = await context.CatalogItems.AsNoTracking()
                .SingleAsync(i => i.Id == persistedId, publishCts.Token);
            Assert.AreEqual(uniqueMarker, persisted.Name);
            Assert.AreEqual(expectedDescription, persisted.Description);
            Assert.AreEqual(expectedPrice, persisted.Price);
            Assert.AreEqual(expectedBrandId, persisted.CatalogBrandId);
            Assert.AreEqual(expectedTypeId, persisted.CatalogTypeId);
            Assert.AreEqual(expectedPictureFileName, persisted.PictureFileName);
            Log($"[ServiceBusReceipt] queue={serviceBus.QueueName}, lease={serviceBus.LeaseId}, subject={received.Subject}, contentType={received.ContentType}, catalogItemId={persistedId}");
        }
        finally
        {
            if (received != null)
            {
                try
                {
                    await receiver.CompleteMessageAsync(received, publishCts.Token);
                    Log($"[ServiceBusCleanup] queue={serviceBus.QueueName}, lease={serviceBus.LeaseId}, catalogItemId={cleanupCatalogItemId ?? "(missing)"}, completed=True");
                }
                catch (Exception ex)
                {
                    Log($"[ServiceBusCleanup] queue={serviceBus.QueueName}, lease={serviceBus.LeaseId}, catalogItemId={cleanupCatalogItemId ?? "(missing)"}, completed=False, error={ex.Message}");
                    throw;
                }
            }
        }
    }

    [TestMethod]
    [TestCategory("Integration")]
    public async Task Catalog_Create_InvalidPayload_DoesNotPublishToServiceBus()
    {
        var serviceBus = HostIntegrationEnvironment.RequireServiceBus();
        await using var catalogDatabase = new SqlServerTestDatabase("eshop_catalog");
        await PrepareCatalogDatabaseAsync(catalogDatabase);

        await using var client = new ServiceBusClient(serviceBus.ConnectionString);
        await using var receiver = client.CreateReceiver(serviceBus.QueueName, new ServiceBusReceiverOptions
        {
            ReceiveMode = ServiceBusReceiveMode.PeekLock
        });

        using var factory = new RealCatalogHostApplicationFactory(catalogDatabase.ConnectionString, serviceBus);
        using var hostClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var (token, _) = await AntiforgeryTokenExtractor.FetchAsync(hostClient, "/catalog/create");
        var uniqueMarker = $"invalid-{serviceBus.LeaseId}-{Guid.NewGuid():N}";
        var form = CatalogFormData.BuildCreateForm(token, name: string.Empty, description: uniqueMarker);
        var response = await hostClient.PostAsync("/catalog/create", new FormUrlEncodedContent(form));
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "Invalid payload should re-render the form.");

        using var publishCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var received = await ReceiveForLeaseAsync(receiver, serviceBus.LeaseId, uniqueMarker, publishCts.Token);
        Assert.IsNull(received, "Invalid create must not emit a Service Bus message.");
    }

    [TestMethod]
    [TestCategory("Integration")]
    public async Task Catalog_Create_WhenPublishFailsAgainstRealServiceBus_ShowsErrorOnDetails()
    {
        var serviceBus = HostIntegrationEnvironment.RequireServiceBus();
        await using var catalogDatabase = new SqlServerTestDatabase("eshop_catalog");
        await PrepareCatalogDatabaseAsync(catalogDatabase);

        var missingQueue = $"{serviceBus.QueueName}-missing-{Guid.NewGuid():N}";
        using var factory = new RealCatalogHostApplicationFactory(
            catalogDatabase.ConnectionString,
            serviceBus,
            configureQueue: options => options.QueueName = missingQueue);
        using var hostClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var (token, _) = await AntiforgeryTokenExtractor.FetchAsync(hostClient, "/catalog/create");
        var uniqueName = $"publish-failure-{serviceBus.LeaseId}-{Guid.NewGuid():N}";
        var response = await hostClient.PostAsync("/catalog/create", new FormUrlEncodedContent(
            CatalogFormData.BuildCreateForm(token, uniqueName, "publish failure verification")));

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location?.OriginalString;
        Assert.IsNotNull(location, "Publish failure should redirect to the details page.");
        StringAssert.StartsWith(location!, "/catalog/details/", StringComparison.OrdinalIgnoreCase);

        var dbOptions = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer(catalogDatabase.ConnectionString)
            .Options;
        await using (var context = new CatalogDbContext(dbOptions))
        {
            var persisted = await context.CatalogItems.AsNoTracking()
                .SingleAsync(item => item.Name == uniqueName);
            Assert.AreEqual(uniqueName, persisted.Name);
        }

        var details = await hostClient.GetAsync(location);
        details.EnsureSuccessStatusCode();
        var html = await details.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "could not be published", "Failure message was not surfaced on the details page.");
    }

    [TestMethod]
    public async Task Catalog_Create_InvalidModel_DoesNotPublish()
    {
        var databaseName = $"catalog-tests-{Guid.NewGuid():N}";

        using var factory = new CatalogHostApplicationFactory(
            configureModule: options =>
            {
                options.UseMockData = true;
            },
            configureServices: services =>
            {
                services.RemoveAll<ICatalogService>();
                services.AddSingleton<DbContextOptions<CatalogDbContext>>(_ =>
                {
                    var builder = new DbContextOptionsBuilder<CatalogDbContext>()
                        .UseInMemoryDatabase(databaseName);
                    return builder.Options;
                });
                services.AddScoped(provider =>
                {
                    var options = provider.GetRequiredService<DbContextOptions<CatalogDbContext>>();
                    return new CatalogDbContext(options);
                });
                services.AddScoped<ICatalogService, CatalogService>();
                services.AddSingleton<PersistedCatalogItemQueuePublisher>();
                services.AddSingleton<ICatalogItemQueuePublisher>(sp =>
                    sp.GetRequiredService<PersistedCatalogItemQueuePublisher>());
            });

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var queuePublisher = factory.Services.GetRequiredService<PersistedCatalogItemQueuePublisher>();

        var (token, _) = await AntiforgeryTokenExtractor.FetchAsync(client, "/catalog/create");
        var form = CatalogFormData.BuildCreateForm(token, name: string.Empty, description: "invalid");
        var response = await client.PostAsync("/catalog/create", new FormUrlEncodedContent(form));
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual(0, queuePublisher.PublishedItems.Count, "Invalid create must not invoke the catalog publisher.");
    }

    [TestMethod]
    public async Task Catalog_Create_WhenPublishFails_ShowsErrorOnDetails()
    {
        var databaseName = $"catalog-tests-{Guid.NewGuid():N}";

        using var factory = new CatalogHostApplicationFactory(
            configureModule: options => options.UseMockData = true,
            configureServices: services =>
            {
                services.RemoveAll<ICatalogService>();
                services.AddSingleton<DbContextOptions<CatalogDbContext>>(_ =>
                {
                    var builder = new DbContextOptionsBuilder<CatalogDbContext>()
                        .UseInMemoryDatabase(databaseName);
                    return builder.Options;
                });
                services.AddScoped(provider =>
                {
                    var options = provider.GetRequiredService<DbContextOptions<CatalogDbContext>>();
                    return new CatalogDbContext(options);
                });
                services.AddScoped<ICatalogService, CatalogService>();
                services.AddSingleton<FailingCatalogItemQueuePublisher>();
                services.AddSingleton<ICatalogItemQueuePublisher>(sp =>
                    sp.GetRequiredService<FailingCatalogItemQueuePublisher>());
            });

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var publisher = factory.Services.GetRequiredService<FailingCatalogItemQueuePublisher>();

        var (token, _) = await AntiforgeryTokenExtractor.FetchAsync(client, "/catalog/create");
        var form = CatalogFormData.BuildCreateForm(token, name: "Publish failure", description: "should show error");
        var response = await client.PostAsync("/catalog/create", new FormUrlEncodedContent(form));

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location?.OriginalString;
        Assert.IsTrue(location?.StartsWith("/catalog/details/", StringComparison.OrdinalIgnoreCase), "Expected redirect to item details.");
        Assert.IsNotNull(publisher.LastPersistedCatalogItemId);
        StringAssert.Contains(location!, publisher.LastPersistedCatalogItemId.Value.ToString(CultureInfo.InvariantCulture));

        var details = await client.GetAsync(location);
        details.EnsureSuccessStatusCode();
        var html = await details.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "could not be published", "Failure message was not surfaced on the details page.");
    }

    private sealed class EmptyCatalogService : ICatalogService
    {
        public CatalogItem? FindCatalogItem(int id) => null;
        public IEnumerable<CatalogBrand> GetCatalogBrands() => Array.Empty<CatalogBrand>();
        public PaginatedItemsViewModel<CatalogItem> GetCatalogItemsPaginated(int pageSize, int pageIndex) => new(pageIndex, pageSize, 0, new List<CatalogItem>());
        public IEnumerable<CatalogType> GetCatalogTypes() => Array.Empty<CatalogType>();
        public void CreateCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();
        public void UpdateCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();
        public void RemoveCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();
        public void Dispose()
        {
        }
    }

    private static async Task<ServiceBusReceivedMessage?> ReceiveForLeaseAsync(
        ServiceBusReceiver receiver,
        string resourceLease,
        string uniqueMarker,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(45);
        while (!cancellationToken.IsCancellationRequested && DateTimeOffset.UtcNow < deadline)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            ServiceBusReceivedMessage? message;
            try
            {
                message = await receiver.ReceiveMessageAsync(
                    remaining > TimeSpan.FromSeconds(5) ? TimeSpan.FromSeconds(5) : remaining,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            if (message is null)
            {
                continue;
            }

            if (MatchesRun(message, resourceLease, uniqueMarker))
            {
                return message;
            }

            await receiver.AbandonMessageAsync(message, cancellationToken: cancellationToken);
        }

        return null;
    }

    private static bool MatchesRun(ServiceBusReceivedMessage message, string resourceLease, string uniqueMarker)
    {
        using var document = JsonDocument.Parse(message.Body);
        var root = document.RootElement;
        return ContainsMarker(root, resourceLease) && ContainsMarker(root, uniqueMarker);
    }

    private static bool ContainsMarker(JsonElement root, string marker)
    {
        if (string.IsNullOrWhiteSpace(marker))
        {
            return false;
        }

        return Contains(root, "Name", marker) ||
               Contains(root, "Description", marker) ||
               Contains(root, "PictureFileName", marker) ||
               Contains(root, "PictureUri", marker);
    }

    private static bool Contains(JsonElement root, string propertyName, string marker)
    {
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var value = element.GetString();
        return !string.IsNullOrEmpty(value) &&
               value.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static class AntiforgeryTokenExtractor
    {
        private static readonly Regex TokenRegex = new(@"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""", RegexOptions.Compiled);

        public static async Task<(string Token, string Html)> FetchAsync(HttpClient client, string requestPath)
        {
            var response = await client.GetAsync(requestPath);
            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync();
            var match = TokenRegex.Match(html);
            if (!match.Success)
            {
                Assert.Fail($"Failed to locate antiforgery token in response for {requestPath}.");
            }

            return (match.Groups[1].Value, html);
        }
    }

    private static class HtmlAssertions
    {
        private static readonly HtmlParser Parser = new();

        public static bool OptionSelected(string html, string selectName, string expectedValue)
        {
            var document = Parser.ParseDocument(html);
            var select = document.QuerySelector($"select[name='{selectName}']");
            if (select == null)
            {
                return false;
            }

            var option = select.QuerySelector($"option[value='{expectedValue}']");
            return option?.HasAttribute("selected") == true;
        }
    }

    private sealed class FailingCatalogItemQueuePublisher : ICatalogItemQueuePublisher
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public FailingCatalogItemQueuePublisher(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        }

        public int? LastPersistedCatalogItemId { get; private set; }

        public async Task PublishAsync(CatalogItem catalogItem, CancellationToken cancellationToken = default)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var exists = await context.CatalogItems.AsNoTracking()
                .AnyAsync(item => item.Id == catalogItem.Id, cancellationToken)
                .ConfigureAwait(false);

            if (!exists)
            {
                throw new InvalidOperationException($"Catalog item {catalogItem.Id} was not persisted before publish.");
            }

            LastPersistedCatalogItemId = catalogItem.Id;
            throw new InvalidOperationException("Simulated publish failure.");
        }
    }

    private static async Task PrepareCatalogDatabaseAsync(SqlServerTestDatabase database)
    {
        await database.InitializeAsync();
        await database.ExecuteAsync(CatalogSchemaScripts.Deployment);
    }

    private void Log(string message) => TestContext?.WriteLine(message);
}
