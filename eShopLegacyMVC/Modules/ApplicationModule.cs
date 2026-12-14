using System;
using System.Configuration;
using System.IO;
using System.Web.Hosting;
using Autofac;
using eShopLegacy.Catalog.Seeding;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Models.Infrastructure;
using eShopLegacyMVC.Services;

namespace eShopLegacyMVC.Modules
{
    public class ApplicationModule : Module
    {
        private bool useMockData;

        public ApplicationModule(bool useMockData)
        {
            this.useMockData = useMockData;
        }
        protected override void Load(ContainerBuilder builder)
        {
            if (this.useMockData)
            {
                builder.RegisterType<CatalogServiceMock>()
                    .As<ICatalogService>()
                    .SingleInstance();
            }
            else
            {
                builder.RegisterType<CatalogService>()
                    .As<ICatalogService>()
                    .InstancePerLifetimeScope();
            }

            builder.RegisterType<CatalogDBContext>()
                .InstancePerLifetimeScope();

            builder.Register(ctx => new CatalogSeedOptions
            {
                UseCustomizationData = bool.Parse(ConfigurationManager.AppSettings["UseCustomizationData"])
            })
                .SingleInstance();

            builder.Register(ctx => new FileSystemCatalogSeedFileProvider(ResolveContentRoot()))
                .AsSelf()
                .SingleInstance();

            builder.Register(ctx => (ICatalogSeedFileProvider)new CompositeCatalogSeedFileProvider(
                    ctx.Resolve<FileSystemCatalogSeedFileProvider>(),
                    EmbeddedCatalogSeedFileProvider.Instance))
                .SingleInstance();

            builder.Register(ctx => (ICatalogPictureSink)new FileSystemCatalogPictureSink(
                    Path.Combine(ResolveContentRoot(), "Pics")))
                .SingleInstance();

            builder.RegisterType<CatalogItemHiLoSequence>()
                .SingleInstance();

            builder.RegisterType<CatalogDataSeeder>()
                .InstancePerLifetimeScope();

            builder.RegisterType<CatalogDBInitializer>()
                .InstancePerLifetimeScope();

            builder.RegisterType<CatalogItemHiLoGenerator>()
                .SingleInstance();
        }

        private static string ResolveContentRoot()
        {
            if (HostingEnvironment.IsHosted)
            {
                var root = HostingEnvironment.ApplicationPhysicalPath;
                if (!string.IsNullOrEmpty(root))
                {
                    return root;
                }
            }

            return AppDomain.CurrentDomain.BaseDirectory;
        }
    }
}