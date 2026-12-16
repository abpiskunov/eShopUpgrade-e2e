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

        var arguments = $"sql-cache create \"{connectionString}\" {schemaName} {tableName}";
        var startInfo = new ProcessStartInfo
        {
            FileName = _dotnetPath,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start dotnet sql-cache.");
        var stderr = await process.StandardError.ReadToEndAsync().ConfigureAwait(false);
        var stdout = await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
        await process.WaitForExitAsync().ConfigureAwait(false);

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"dotnet sql-cache failed:\nSTDOUT: {stdout}\nSTDERR: {stderr}");
        }
    }
}
