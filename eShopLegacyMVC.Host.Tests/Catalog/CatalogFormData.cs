using System.Collections.Generic;
using System.Globalization;

namespace eShopLegacyMVC.Host.Tests.Catalog;

internal static class CatalogFormData
{
    public static Dictionary<string, string> BuildEditForm(string token, int id, string name) =>
        new()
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

    public static Dictionary<string, string> BuildCreateForm(string token, string name, string description, string pictureFileName = "1.png") =>
        new()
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
