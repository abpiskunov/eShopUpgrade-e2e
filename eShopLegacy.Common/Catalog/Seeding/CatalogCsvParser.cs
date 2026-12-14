using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using eShopLegacyMVC.Models;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

internal static class CatalogCsvParser
{
    private static readonly Regex CsvSplitRegex = new(",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)", RegexOptions.Compiled);

    private static readonly string[] ItemRequiredHeaders =
    {
        "catalogtypename",
        "catalogbrandname",
        "description",
        "name",
        "price",
        "picturefilename"
    };

    private static readonly string[] ItemOptionalHeaders =
    {
        "availablestock",
        "restockthreshold",
        "maxstockthreshold",
        "onreorder"
    };

    public static IReadOnlyList<CatalogType> ReadCatalogTypes(Stream csvStream)
    {
        using var reader = CreateReader(csvStream);
        var headers = ReadHeaders(reader, new[] { "catalogtype" });

        return ReadRows(reader)
            .Select(row => CreateCatalogType(row, headers))
            .Where(item => item != null)
            .Select(item => item!)
            .ToList();
    }

    public static IReadOnlyList<CatalogBrand> ReadCatalogBrands(Stream csvStream)
    {
        using var reader = CreateReader(csvStream);
        var headers = ReadHeaders(reader, new[] { "catalogbrand" });

        return ReadRows(reader)
            .Select(row => CreateCatalogBrand(row, headers))
            .Where(item => item != null)
            .Select(item => item!)
            .ToList();
    }

    public static IReadOnlyList<CatalogItem> ReadCatalogItems(
        Stream csvStream,
        IReadOnlyDictionary<string, int> catalogTypeLookup,
        IReadOnlyDictionary<string, int> catalogBrandLookup)
    {
        using var reader = CreateReader(csvStream);
        var headers = ReadHeaders(reader, ItemRequiredHeaders, ItemOptionalHeaders);

        return ReadRows(reader)
            .Select(row => CreateCatalogItem(row, headers, catalogTypeLookup, catalogBrandLookup))
            .Where(item => item != null)
            .Select(item => item!)
            .ToList();
    }

    private static TextReader CreateReader(Stream stream)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        return new StreamReader(stream);
    }

    private static IEnumerable<string[]> ReadRows(TextReader reader)
    {
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            yield return CsvSplitRegex.Split(line);
        }
    }

    private static string[] ReadHeaders(TextReader reader, string[] requiredHeaders, string[]? optionalHeaders = null)
    {
        var headerLine = reader.ReadLine();
        if (headerLine == null)
        {
            throw new InvalidOperationException("CSV header row is missing.");
        }

        var headers = headerLine
            .Split(',')
            .Select(h => h.Trim().ToLowerInvariant())
            .ToArray();

        if (headers.Length < requiredHeaders.Length)
        {
            throw new InvalidOperationException(
                $"Required header count '{requiredHeaders.Length}' exceeds CSV header count '{headers.Length}'.");
        }

        if (optionalHeaders != null &&
            headers.Length > requiredHeaders.Length + optionalHeaders.Length)
        {
            throw new InvalidOperationException(
                $"CSV header count '{headers.Length}' exceeds the allowed total of required '{requiredHeaders.Length}' plus optional '{optionalHeaders.Length}'.");
        }

        foreach (var header in requiredHeaders)
        {
            if (!headers.Contains(header.ToLowerInvariant()))
            {
                throw new InvalidOperationException($"CSV file is missing required header '{header}'.");
            }
        }

        return headers;
    }

    private static CatalogType? CreateCatalogType(string[] row, string[] headers)
    {
        var value = ExtractRequiredValue(row, headers, "catalogtype");
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("catalog Type Name is empty");
        }

        return new CatalogType { Type = value };
    }

    private static CatalogBrand? CreateCatalogBrand(string[] row, string[] headers)
    {
        var value = ExtractRequiredValue(row, headers, "catalogbrand");
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("catalog Brand Name is empty");
        }

        return new CatalogBrand { Brand = value };
    }

    private static CatalogItem? CreateCatalogItem(
        string[] columns,
        string[] headers,
        IReadOnlyDictionary<string, int> catalogTypeLookup,
        IReadOnlyDictionary<string, int> catalogBrandLookup)
    {
        if (columns.Length != headers.Length)
        {
            throw new InvalidOperationException(
                $"Column count '{columns.Length}' does not match header count '{headers.Length}'.");
        }

        var catalogTypeName = ExtractRequiredValue(columns, headers, "catalogtypename");
        if (!catalogTypeLookup.TryGetValue(catalogTypeName, out var catalogTypeId))
        {
            throw new InvalidOperationException($"type={catalogTypeName} does not exist in catalogTypes");
        }

        var catalogBrandName = ExtractRequiredValue(columns, headers, "catalogbrandname");
        if (!catalogBrandLookup.TryGetValue(catalogBrandName, out var catalogBrandId))
        {
            throw new InvalidOperationException($"brand={catalogBrandName} does not exist in catalogBrands");
        }

        var priceString = ExtractRequiredValue(columns, headers, "price");
        if (!decimal.TryParse(priceString, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price))
        {
            throw new InvalidOperationException($"price={priceString} is not a valid decimal number");
        }

        var item = new CatalogItem
        {
            CatalogTypeId = catalogTypeId,
            CatalogBrandId = catalogBrandId,
            Description = ExtractRequiredValue(columns, headers, "description"),
            Name = ExtractRequiredValue(columns, headers, "name"),
            Price = price,
            PictureFileName = ExtractRequiredValue(columns, headers, "picturefilename")
        };

        PopulateOptionalInt(columns, headers, "availablestock", value => item.AvailableStock = value);
        PopulateOptionalInt(columns, headers, "restockthreshold", value => item.RestockThreshold = value);
        PopulateOptionalInt(columns, headers, "maxstockthreshold", value => item.MaxStockThreshold = value);
        PopulateOptionalBool(columns, headers, "onreorder", value => item.OnReorder = value);

        return item;
    }

    private static string ExtractRequiredValue(string[] row, string[] headers, string header)
    {
        var index = Array.IndexOf(headers, header);
        if (index < 0 || index >= row.Length)
        {
            throw new InvalidOperationException($"CSV row is missing required column '{header}'.");
        }

        return NormalizeValue(row[index]);
    }

    private static void PopulateOptionalInt(string[] row, string[] headers, string header, Action<int> setter)
    {
        var index = Array.IndexOf(headers, header);
        if (index == -1)
        {
            return;
        }

        var value = NormalizeValue(row[index]);
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            throw new InvalidOperationException($"{header}={value} is not a valid integer");
        }

        setter(parsed);
    }

    private static void PopulateOptionalBool(string[] row, string[] headers, string header, Action<bool> setter)
    {
        var index = Array.IndexOf(headers, header);
        if (index == -1)
        {
            return;
        }

        var value = NormalizeValue(row[index]);
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        if (!bool.TryParse(value, out var parsed))
        {
            throw new InvalidOperationException($"{header}={value} is not a valid boolean");
        }

        setter(parsed);
    }

    private static string NormalizeValue(string value)
    {
        if (value == null)
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        var withoutQuotes = trimmed;
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"')
        {
            withoutQuotes = trimmed.Substring(1, trimmed.Length - 2);
        }

        var unescaped = withoutQuotes.Replace("\"\"", "\"");
        return unescaped.Trim();
    }
}
