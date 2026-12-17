using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AngleSharp.Html.Parser;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Messaging;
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

        var form = BuildEditForm(token, itemId, name: "Updated Hoodie");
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

        var form = BuildEditForm(token, itemId, name: string.Empty);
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
        var form = BuildCreateForm(token, name: "Queue-Test Item", description: "Persist before publish", pictureFileName: "queue.png");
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

    private static Dictionary<string, string> BuildEditForm(string token, int id, string name)
    {
        return new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Id"] = id.ToString(CultureInfo.InvariantCulture),
            ["Name"] = name,
            ["Description"] = "Updated description",
            ["Price"] = "25.50",
            ["PictureFileName"] = "1.png",
            ["CatalogBrandId"] = "2",
            ["CatalogTypeId"] = "2",
            ["AvailableStock"] = "50",
            ["RestockThreshold"] = "5",
            ["MaxStockThreshold"] = "100",
            ["OnReorder"] = "false"
        };
    }

    private static Dictionary<string, string> BuildCreateForm(string token, string name, string description, string pictureFileName = "1.png")
    {
        return new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Name"] = name,
            ["Description"] = description,
            ["Price"] = "17.99",
            ["CatalogBrandId"] = "2",
            ["CatalogTypeId"] = "2",
            ["PictureFileName"] = pictureFileName,
            ["AvailableStock"] = "20",
            ["RestockThreshold"] = "2",
            ["MaxStockThreshold"] = "60",
            ["OnReorder"] = "false"
        };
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
}
