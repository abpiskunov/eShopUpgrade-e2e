using System;
using System.Data.Entity;
using eShopLegacy.Catalog.Seeding;

namespace eShopLegacyMVC.Models.Infrastructure
{
    public class CatalogDBInitializer : CreateDatabaseIfNotExists<CatalogDBContext>
    {
        private readonly CatalogDataSeeder _seeder;

        public CatalogDBInitializer(CatalogDataSeeder seeder)
        {
            _seeder = seeder ?? throw new ArgumentNullException(nameof(seeder));
        }

        protected override void Seed(CatalogDBContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _seeder.Seed(context);
        }
    }
}