using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Infrastructure;
using System.Linq;
using System.Reflection;
using eShopLegacy.Catalog.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Test.Models
{
    [TestClass]
    public class CatalogModelConfigurationMetadataTests
    {
        private static readonly DbModel Model = BuildModel();

        [TestMethod]
        public void CatalogItem_TableAndKeys_MatchLegacySchema()
        {
            Assert.AreEqual("Catalog", GetStoreTableName("CatalogItem"));

            var table = GetStoreEntityType("CatalogItem");
            Assert.AreEqual(1, table.KeyProperties.Count);
            Assert.AreEqual("Id", table.KeyProperties.Single().Name);

            Assert.IsFalse(table.Properties.Single(p => p.Name == "Id").Nullable);
            Assert.IsFalse(table.Properties.Single(p => p.Name == "CatalogBrandId").Nullable);
            Assert.IsFalse(table.Properties.Single(p => p.Name == "CatalogTypeId").Nullable);
        }

        [TestMethod]
        public void CatalogItem_StringColumns_PreserveMaxLengths()
        {
            Assert.AreEqual(50, GetMaxLength("CatalogItem", "Name"));
            Assert.IsNull(GetMaxLength("CatalogItem", "PictureFileName"));
            Assert.IsNull(GetConceptualEntityType("CatalogItem").Properties.SingleOrDefault(p => p.Name == "PictureUri"));
        }

        [TestMethod]
        public void CatalogItem_PriceColumn_PreservesPrecision()
        {
            var price = GetConceptualProperty("CatalogItem", "Price");

            Assert.AreEqual(PrimitiveTypeKind.Decimal, GetPrimitiveKind(price));
            Assert.AreEqual(18, Convert.ToInt32(price.TypeUsage.Facets["Precision"].Value));
            Assert.AreEqual(2, Convert.ToInt32(price.TypeUsage.Facets["Scale"].Value));
        }

        [TestMethod]
        public void CatalogBrandAndType_StringColumns_PreserveSchema()
        {
            Assert.AreEqual("CatalogBrand", GetStoreTableName("CatalogBrand"));
            Assert.AreEqual("CatalogType", GetStoreTableName("CatalogType"));
            Assert.AreEqual(100, GetMaxLength("CatalogBrand", "Brand"));
            Assert.AreEqual(100, GetMaxLength("CatalogType", "Type"));
        }

        private static DbModel BuildModel()
        {
            var builder = new DbModelBuilder(DbModelBuilderVersion.Latest);
            CatalogModelConfiguration.Configure(builder);
            return builder.Build(new DbProviderInfo("System.Data.SqlClient", "2012"));
        }

        private static EntityType GetStoreEntityType(string entityName) =>
            GetStoreEntitySet(entityName).ElementType;

        private static string GetStoreTableName(string entityName)
        {
            var entitySet = GetStoreEntitySet(entityName);
            return entitySet.Table ?? entitySet.Name;
        }

        private static int? GetMaxLength(string entityName, string propertyName)
        {
            var property = GetConceptualProperty(entityName, propertyName);
            var facet = property.TypeUsage.Facets.SingleOrDefault(f => f.Name == "MaxLength");
            if (facet == null || facet.IsUnbounded || facet.Value == null)
            {
                return null;
            }

            return facet.Value as int?;
        }

        private static EdmProperty GetConceptualProperty(string entityName, string propertyName) =>
            GetConceptualEntityType(entityName).Properties.Single(p => p.Name == propertyName);

        private static PrimitiveTypeKind GetPrimitiveKind(EdmProperty property)
        {
            return ((PrimitiveType)property.TypeUsage.EdmType).PrimitiveTypeKind;
        }

        private static EntityType GetConceptualEntityType(string entityName)
        {
            return Model.ConceptualModel.EntityTypes.Single(e => e.Name == entityName);
        }

        private static EntitySet GetStoreEntitySet(string entityName)
        {
            var containers = GetStoreContainers(Model.StoreModel);
            var container = containers.Single();

            var entitySet = container.EntitySets.SingleOrDefault(s => s.ElementType.Name == entityName);
            if (entitySet == null)
            {
                Assert.Fail($"Entity set for '{entityName}' not found. Available sets: {string.Join(", ", container.EntitySets.Select(s => s.ElementType.Name))}");
            }

            return entitySet;
        }

        private static IEnumerable<EntityContainer> GetStoreContainers(EdmModel storeModel)
        {
            var containersProperty = typeof(EdmModel).GetProperty("Containers", BindingFlags.Instance | BindingFlags.NonPublic);
            if (containersProperty == null)
            {
                throw new InvalidOperationException("Cannot locate store containers on EdmModel.");
            }

            return (IEnumerable<EntityContainer>)(containersProperty.GetValue(storeModel) ?? Array.Empty<EntityContainer>());
        }
    }
}
