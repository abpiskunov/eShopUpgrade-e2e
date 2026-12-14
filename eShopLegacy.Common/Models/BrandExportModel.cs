namespace eShopLegacyMVC.Models
{
    /// <summary>
    /// Contract shared with downstream consumers for brand exports.
    /// </summary>
    public class BrandExportModel
    {
        public int Id { get; set; }

        public string Brand { get; set; } = string.Empty;
    }
}
