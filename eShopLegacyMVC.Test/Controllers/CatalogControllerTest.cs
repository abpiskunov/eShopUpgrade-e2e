using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Messaging;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Controllers;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using eShopLegacyMVC.ViewModel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace eShopLegacyMVC.Test.Controllers;

[TestClass]
public sealed class CatalogControllerTests
{
    private CatalogController _controller = null!;
    private Mock<ICatalogService> _catalogService = null!;
    private Mock<ICatalogItemQueuePublisher> _queuePublisher = null!;
    private Mock<ICatalogItemPictureUriBuilder> _pictureUriBuilder = null!;
    private DefaultHttpContext _httpContext = null!;

    [TestInitialize]
    public void SetUp()
    {
        _catalogService = new Mock<ICatalogService>(MockBehavior.Strict);
        _queuePublisher = new Mock<ICatalogItemQueuePublisher>(MockBehavior.Strict);
        _pictureUriBuilder = new Mock<ICatalogItemPictureUriBuilder>(MockBehavior.Strict);
        _pictureUriBuilder
            .Setup(builder => builder.Build(It.IsAny<HttpContext>(), It.IsAny<int>()))
            .Returns<HttpContext, int>((_, id) => $"https://cdn.test/{id}.png");

        _httpContext = new DefaultHttpContext();
        _controller = new CatalogController(
            _catalogService.Object,
            _queuePublisher.Object,
            _pictureUriBuilder.Object,
            NullLogger<CatalogController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = _httpContext
            },
            TempData = new TempDataDictionary(_httpContext, Mock.Of<ITempDataProvider>())
        };
    }

    [TestMethod]
    public void Details_WithNullId_ReturnsBadRequest()
    {
        var result = _controller.Details(null);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }

    [TestMethod]
    public void Details_WhenItemMissing_ReturnsNotFound()
    {
        _catalogService.Setup(s => s.FindCatalogItem(999)).Returns((CatalogItem?)null);

        var result = _controller.Details(999);

        Assert.IsInstanceOfType(result, typeof(NotFoundResult));
    }

    [TestMethod]
    public void Index_PaginatesAndAppliesPictureUris()
    {
        var items = new[]
        {
            new CatalogItem { Id = 1, Name = "First" },
            new CatalogItem { Id = 2, Name = "Second" }
        };
        var page = new PaginatedItemsViewModel<CatalogItem>(pageIndex: 2, pageSize: 5, count: 20, data: items);
        _catalogService.Setup(s => s.GetCatalogItemsPaginated(5, 2)).Returns(page);

        var result = _controller.Index(pageSize: 5, pageIndex: 2) as ViewResult;

        Assert.IsNotNull(result);
        var model = result.Model as PaginatedItemsViewModel<CatalogItem>;
        Assert.IsNotNull(model);
        Assert.AreEqual(2, model.Data.Count());
        foreach (var item in model.Data)
        {
            Assert.AreEqual($"https://cdn.test/{item.Id}.png", item.PictureUri);
        }
        _catalogService.Verify(s => s.GetCatalogItemsPaginated(5, 2), Times.Once);
    }

    [TestMethod]
    public void Create_Get_PopulatesSelections()
    {
        SetupSelections();

        var result = _controller.Create() as ViewResult;

        Assert.IsNotNull(result);
        Assert.IsInstanceOfType(result.Model, typeof(CatalogItem));
        AssertSelectList("CatalogBrandId", expectedCount: 1);
        AssertSelectList("CatalogTypeId", expectedCount: 1);
    }

    [TestMethod]
    public async Task Create_Post_WithNullPayload_ReturnsBadRequest()
    {
        var result = await _controller.Create(null, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }

    [TestMethod]
    public async Task Create_Post_InvalidModel_ReturnsViewAndDoesNotPublish()
    {
        SetupSelections();
        var item = CreateItem();
        _controller.ModelState.AddModelError("Name", "Required");

        var result = await _controller.Create(item, CancellationToken.None) as ViewResult;

        Assert.IsNotNull(result);
        Assert.AreSame(item, result.Model);
        AssertSelectList("CatalogBrandId", expectedCount: 1);
        _catalogService.Verify(s => s.CreateCatalogItem(It.IsAny<CatalogItem>()), Times.Never);
        _queuePublisher.Verify(p => p.PublishAsync(It.IsAny<CatalogItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task Create_Post_SendsToQueueAndRedirectsOnSuccess()
    {
        SetupSelections();
        var item = CreateItem();
        _catalogService.Setup(s => s.CreateCatalogItem(item));
        _queuePublisher.Setup(p => p.PublishAsync(item, CancellationToken.None)).Returns(Task.CompletedTask);

        var result = await _controller.Create(item, CancellationToken.None) as RedirectToActionResult;

        Assert.IsNotNull(result);
        Assert.AreEqual(nameof(CatalogController.Index), result.ActionName);
        _catalogService.Verify(s => s.CreateCatalogItem(item), Times.Once);
        _queuePublisher.Verify(p => p.PublishAsync(item, CancellationToken.None), Times.Once);
        _pictureUriBuilder.Verify(b => b.Build(_httpContext, item.Id), Times.Once);
    }

    [TestMethod]
    public async Task Create_Post_PublishFailureRetainsSavedItemAndRedirectsToDetails()
    {
        SetupSelections();
        var item = CreateItem();
        var savedSnapshots = new List<CatalogItem>();
        var sequence = new MockSequence();
        _catalogService
            .InSequence(sequence)
            .Setup(s => s.CreateCatalogItem(item))
            .Callback<CatalogItem>(entity =>
            {
                entity.Id = 42;
                savedSnapshots.Add(Clone(entity));
            });
        _queuePublisher
            .InSequence(sequence)
            .Setup(p => p.PublishAsync(It.Is<CatalogItem>(ci => ci.Id == 42), CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("queue down"));

        var result = await _controller.Create(item, CancellationToken.None) as RedirectToActionResult;

        Assert.IsNotNull(result);
        Assert.AreEqual(nameof(CatalogController.Details), result.ActionName);
        Assert.AreEqual(42, result.RouteValues?["id"]);
        Assert.AreEqual(
            "The catalog item was saved but could not be published. Please retry from the item details page.",
            _controller.TempData["CatalogPublishError"]);
        _catalogService.Verify(s => s.CreateCatalogItem(item), Times.Once);
        _queuePublisher.Verify(p => p.PublishAsync(It.Is<CatalogItem>(ci => ci.Id == 42), CancellationToken.None), Times.Once);
        CollectionAssert.AreEqual(new[] { 42 }, savedSnapshots.ConvertAll(i => i.Id));
        Assert.AreEqual("Item 1", savedSnapshots[0].Name);
    }

    [TestMethod]
    public void Edit_Get_WithNullId_ReturnsBadRequest()
    {
        var result = _controller.Edit((int?)null);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }

    [TestMethod]
    public void Edit_Get_NotFoundWhenMissing()
    {
        _catalogService.Setup(s => s.FindCatalogItem(5)).Returns((CatalogItem?)null);

        var result = _controller.Edit(5);

        Assert.IsInstanceOfType(result, typeof(NotFoundResult));
    }

    [TestMethod]
    public void Edit_Get_ReturnsViewWithSelections()
    {
        SetupSelections();
        var item = CreateItem();
        _catalogService.Setup(s => s.FindCatalogItem(item.Id)).Returns(item);

        var result = _controller.Edit(item.Id) as ViewResult;

        Assert.IsNotNull(result);
        Assert.AreSame(item, result.Model);
        AssertSelectList("CatalogBrandId", expectedCount: 1);
    }

    [TestMethod]
    public void Edit_Post_RouteMismatch_ReturnsBadRequest()
    {
        var item = CreateItem(id: 10);

        var result = _controller.Edit(9, item);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }

    [TestMethod]
    public void Edit_Post_InvalidModelReturnsView()
    {
        SetupSelections();
        var item = CreateItem();
        _controller.ModelState.AddModelError("Name", "Required");

        var result = _controller.Edit(item.Id, item) as ViewResult;

        Assert.IsNotNull(result);
        Assert.AreSame(item, result.Model);
        _catalogService.Verify(s => s.UpdateCatalogItem(It.IsAny<CatalogItem>()), Times.Never);
    }

    [TestMethod]
    public void Edit_Post_UpdatesAndRedirects()
    {
        var item = CreateItem();
        _catalogService.Setup(s => s.UpdateCatalogItem(item));

        var result = _controller.Edit(item.Id, item) as RedirectToActionResult;

        Assert.IsNotNull(result);
        Assert.AreEqual(nameof(CatalogController.Index), result.ActionName);
        _catalogService.Verify(s => s.UpdateCatalogItem(item), Times.Once);
    }

    [TestMethod]
    public void Delete_Get_WithNullId_ReturnsBadRequest()
    {
        var result = _controller.Delete(null);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }

    [TestMethod]
    public void Delete_Get_NotFoundWhenMissing()
    {
        _catalogService.Setup(s => s.FindCatalogItem(1)).Returns((CatalogItem?)null);

        var result = _controller.Delete(1);

        Assert.IsInstanceOfType(result, typeof(NotFoundResult));
    }

    [TestMethod]
    public void DeleteConfirmed_WhenMissing_ReturnsNotFound()
    {
        _catalogService.Setup(s => s.FindCatalogItem(1)).Returns((CatalogItem?)null);

        var result = _controller.DeleteConfirmed(1);

        Assert.IsInstanceOfType(result, typeof(NotFoundResult));
    }

    [TestMethod]
    public void DeleteConfirmed_RemovesItemAndRedirects()
    {
        var item = CreateItem();
        _catalogService.Setup(s => s.FindCatalogItem(item.Id)).Returns(item);
        _catalogService.Setup(s => s.RemoveCatalogItem(item));

        var result = _controller.DeleteConfirmed(item.Id) as RedirectToActionResult;

        Assert.IsNotNull(result);
        Assert.AreEqual(nameof(CatalogController.Index), result.ActionName);
        _catalogService.Verify(s => s.RemoveCatalogItem(item), Times.Once);
    }

    private void SetupSelections()
    {
        _catalogService.Setup(s => s.GetCatalogBrands()).Returns(new[]
        {
            new CatalogBrand { Id = 7, Brand = "Contoso" }
        });
        _catalogService.Setup(s => s.GetCatalogTypes()).Returns(new[]
        {
            new CatalogType { Id = 9, Type = "Accessories" }
        });
    }

    private CatalogItem CreateItem(int id = 1) =>
        new()
        {
            Id = id,
            Name = $"Item {id}",
            CatalogBrandId = 7,
            CatalogTypeId = 9,
            Price = 10
        };

    private void AssertSelectList(string propertyName, int expectedCount)
    {
        var value = _controller.ViewData[propertyName];
        Assert.IsNotNull(value, $"{propertyName} select list missing.");
        var selectList = value as SelectList;
        Assert.IsNotNull(selectList, $"{propertyName} select list type mismatch.");
        Assert.AreEqual(expectedCount, selectList.Count());
    }

    private static CatalogItem Clone(CatalogItem item) =>
        new()
        {
            Id = item.Id,
            Name = item.Name,
            CatalogBrandId = item.CatalogBrandId,
            CatalogTypeId = item.CatalogTypeId,
            Price = item.Price,
            Description = item.Description,
            PictureFileName = item.PictureFileName
        };
}
