using eShopLegacy.Catalog.Seeding;

namespace eShopLegacyMVC.Models
{
    public class CatalogItemHiLoGenerator
    {
        private readonly CatalogItemHiLoSequence sequence;

        public CatalogItemHiLoGenerator(CatalogItemHiLoSequence sequence)
        {
            this.sequence = sequence;
        }

        public int GetNextSequenceValue(CatalogDBContext db)
        {
            return sequence.GetNextValue(
                () => CatalogSequenceExecutor.FetchNextValue(db.Database, CatalogSequenceNames.CatalogItems));
        }
    }
}