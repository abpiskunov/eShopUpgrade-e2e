using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SqlServerCacheTableManager
{
    private readonly string _dotnetPath;

    public SqlServerCacheTableManager(string? dotnetPath = null)
    {
        _dotnetPath = dotnetPath ?? "dotnet";
    }

    public async Task CreateAsync(string connectionString, string schemaName, string tableName)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            throw new ArgumentNullException(nameof(connectionString));
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = _dotnetPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("sql-cache");
        startInfo.ArgumentList.Add("create");
        startInfo.ArgumentList.Add(connectionString);
        startInfo.ArgumentList.Add(schemaName);
        startInfo.ArgumentList.Add(tableName);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start dotnet sql-cache.");
        var stderr = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync().ConfigureAwait(false);
        await Task.WhenAll(stderr, stdout).ConfigureAwait(false);

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"dotnet sql-cache failed:\nSTDOUT: {stdout.Result}\nSTDERR: {stderr.Result}");
        }
    }
}
