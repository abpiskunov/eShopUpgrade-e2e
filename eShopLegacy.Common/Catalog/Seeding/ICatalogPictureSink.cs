using System.IO;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

public interface ICatalogPictureSink
{
    void ReplacePicturesFromArchive(Stream archiveStream);
}
