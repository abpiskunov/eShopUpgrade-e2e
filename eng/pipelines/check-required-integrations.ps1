[CmdletBinding()]
param(
    [Parameter()]
    [string]$ResultsDirectory = "artifacts/test-results",
    [Parameter()]
    [string[]]$RequiredTests = @(
        "eShopLegacyMVC.Host.Tests.Catalog.CatalogIntegrationTests.Catalog_Create_WithRealProviders_PublishesAndPersists",
        "eShopLegacyMVC.Host.Tests.Catalog.CatalogIntegrationTests.Catalog_Create_InvalidPayload_DoesNotPublishToServiceBus",
        "eShopLegacyMVC.Host.Tests.Catalog.CatalogIntegrationTests.Catalog_Create_WhenPublishFailsAgainstRealServiceBus_ShowsErrorOnDetails",
        "eShopLegacyMVC.Host.Tests.Storage.AzureBlobStorageHostTests.DocumentsEndpoints_WorkAgainstRealAzureBlobStorage",
        "eShopLegacyMVC.Host.Tests.Session.SqlServerSessionTests.Session_MetadataPersistsAcrossInstancesAndRequests",
        "eShopLegacyMVC.Host.Tests.Session.SqlServerSessionTests.Session_RetainsDemoItemAcrossHostRestart",
        "eShopLegacy.ProviderIntegrationTests.ServiceBusIntegrationTests.CatalogItemPublisher_SendsAndReceivesMessage",
        "eShopLegacy.ProviderIntegrationTests.AzureBlobIntegrationTests.DocumentStorage_RoundTripsBytesAndOverwrite",
        "eShopLegacy.ProviderIntegrationTests.SqlServerCacheIntegrationTests.SqlServerCache_SlidingExpirationExpiresWithoutRefresh"
    )
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $ResultsDirectory)) {
    throw "Results directory '$ResultsDirectory' does not exist."
}

$trxFiles = Get-ChildItem -LiteralPath $ResultsDirectory -Filter *.trx -Recurse | Sort-Object FullName
if (-not $trxFiles) {
    throw "No TRX files were found under '$ResultsDirectory'."
}

$namespace = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"
$testOutcomes = @{}

foreach ($file in $trxFiles) {
    Write-Verbose "Scanning TRX: $($file.FullName)"
    $content = Get-Content -LiteralPath $file.FullName -Raw
    if ([string]::IsNullOrWhiteSpace($content)) {
        Write-Warning "TRX file '$($file.FullName)' was empty."
        continue
    }

    $document = New-Object System.Xml.XmlDocument
    $document.LoadXml($content)
    $nsManager = New-Object System.Xml.XmlNamespaceManager($document.NameTable)
    $nsManager.AddNamespace("t", $namespace)

    $unitTestDefinitions = @{}
    foreach ($unit in $document.SelectNodes("//t:UnitTest", $nsManager)) {
        $idAttr = $unit.Attributes["id"]
        $id = if ($idAttr) { $idAttr.Value } else { $null }
        $nameAttr = $unit.Attributes["name"]
        $name = if ($nameAttr) { $nameAttr.Value } else { $null }
        if ([string]::IsNullOrWhiteSpace($id) -or [string]::IsNullOrWhiteSpace($name)) {
            continue
        }

        $testMethodNode = $unit.SelectSingleNode("t:TestMethod", $nsManager)
        $classAttribute = if ($testMethodNode) { $testMethodNode.Attributes["className"] } else { $null }
        $className = if ($classAttribute) { $classAttribute.Value } else { $null }
        $fullName = if ([string]::IsNullOrWhiteSpace($className)) { $name } else { "$className.$name" }

        if (-not $unitTestDefinitions.ContainsKey($id)) {
            $unitTestDefinitions[$id] = [pscustomobject]@{
                DisplayName = $name
                FullName    = $fullName
            }
        }
    }

    foreach ($result in $document.SelectNodes("//t:UnitTestResult", $nsManager)) {
        $testIdAttribute = $result.Attributes["testId"]
        $testId = if ($testIdAttribute) { $testIdAttribute.Value } else { $null }
        if ([string]::IsNullOrWhiteSpace($testId)) {
            continue
        }

        $definition = $unitTestDefinitions[$testId]
        if (-not $definition) {
            continue
        }

        $identifier = if ([string]::IsNullOrWhiteSpace($definition.FullName)) { $definition.DisplayName } else { $definition.FullName }
        if ([string]::IsNullOrWhiteSpace($identifier)) {
            continue
        }

        $outcomeAttribute = $result.Attributes["outcome"]
        $outcome = if ($outcomeAttribute) { $outcomeAttribute.Value } else { $null }
        $outcome = if ([string]::IsNullOrWhiteSpace($outcome)) { "Unknown" } else { $outcome }

        if (-not $testOutcomes.ContainsKey($identifier) -or $testOutcomes[$identifier].Outcome -ne "Failed") {
            $testOutcomes[$identifier] = [pscustomobject]@{
                Outcome = $outcome
                Source  = $file.FullName
            }
        }
    }
}

$missing = @()
foreach ($required in $RequiredTests) {
    if (-not $testOutcomes.ContainsKey($required)) {
        $missing += "$required (not discovered)"
        continue
    }

    $outcome = $testOutcomes[$required].Outcome
    if ($outcome -ne "Passed") {
        $missing += "$required (outcome: $outcome in $($testOutcomes[$required].Source))"
    }
}

if ($missing.Count -gt 0) {
    throw "Required integration coverage missing:`n - $($missing -join "`n - ")"
}

Write-Host "Verified required integration coverage:" -ForegroundColor Green
$RequiredTests | ForEach-Object { Write-Host " - $_" }
