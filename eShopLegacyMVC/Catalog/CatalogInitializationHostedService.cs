using System;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Initialization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace eShopLegacyMVC.Catalog;

internal sealed class CatalogInitializationHostedService : IHostedService
{
    private readonly CatalogInitializationService _initializationService;
    private readonly ILogger<CatalogInitializationHostedService> _logger;

    public CatalogInitializationHostedService(
        CatalogInitializationService initializationService,
        ILogger<CatalogInitializationHostedService> logger)
    {
        _initializationService = initializationService ?? throw new ArgumentNullException(nameof(initializationService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Ensuring catalog data is initialized.");
        await _initializationService.InitializeAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
