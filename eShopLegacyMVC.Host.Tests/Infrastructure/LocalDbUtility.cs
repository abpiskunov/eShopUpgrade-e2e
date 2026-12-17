using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using Microsoft.Data.SqlClient;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal static class LocalDbUtility
{
    private static readonly object InstallLock = new();
    private static string? _localDbExecutable;

    public static void EnsureInstalled()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("SqlLocalDB is only available on Windows hosts.");
        }

        if (TryResolveExecutable(out _localDbExecutable))
        {
            return;
        }

        lock (InstallLock)
        {
            if (TryResolveExecutable(out _localDbExecutable))
            {
                return;
            }

            DownloadAndInstall();
            if (!TryResolveExecutable(out _localDbExecutable))
            {
                throw new InvalidOperationException("SqlLocalDB.exe was not found after installation.");
            }
        }
    }

    public static void EnsureInstance(string instanceName)
    {
        EnsureInstalled();

        if (!InstanceExists(instanceName))
        {
            RunLocalDbCommand($"create \"{instanceName}\" -s");
        }
        else
        {
            RunLocalDbCommand($"start \"{instanceName}\"", treatNotFoundAsSuccess: true);
        }
    }

    public static string BuildConnectionString(string instanceName, string databaseName)
    {
        return @$"Server=(localdb)\{instanceName};Integrated Security=True;MultipleActiveResultSets=True;Initial Catalog={databaseName}";
    }

    public static void CreateOrReplaceDatabase(string instanceName, string databaseName)
    {
        var masterConnection = @$"Server=(localdb)\{instanceName};Integrated Security=True;Initial Catalog=master";
        using var connection = new SqlConnection(masterConnection);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = $@"
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = @name)
BEGIN
    ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{databaseName}];
END;
CREATE DATABASE [{databaseName}];";
        command.Parameters.AddWithValue("@name", databaseName);
        command.ExecuteNonQuery();
    }

    public static void DropDatabase(string instanceName, string databaseName)
    {
        var masterConnection = @$"Server=(localdb)\{instanceName};Integrated Security=True;Initial Catalog=master";
        using var connection = new SqlConnection(masterConnection);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = $@"
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = @name)
BEGIN
    ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{databaseName}];
END;";
        command.Parameters.AddWithValue("@name", databaseName);
        command.ExecuteNonQuery();
    }

    public static void ExecuteBatch(string connectionString, string sqlScript)
    {
        var batches = SplitSqlBatches(sqlScript);
        using var connection = new SqlConnection(connectionString);
        connection.Open();

        foreach (var batch in batches)
        {
            if (string.IsNullOrWhiteSpace(batch))
            {
                continue;
            }

            using var command = connection.CreateCommand();
            command.CommandText = batch;
            command.ExecuteNonQuery();
        }
    }

    private static IEnumerable<string> SplitSqlBatches(string script)
    {
        var builder = new StringBuilder();
        using var reader = new StringReader(script);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                yield return builder.ToString();
                builder.Clear();
            }
            else
            {
                builder.AppendLine(line);
            }
        }

        if (builder.Length > 0)
        {
            yield return builder.ToString();
        }
    }

    private static bool InstanceExists(string instanceName)
    {
        var result = RunLocalDbCommand($"info \"{instanceName}\"", treatNotFoundAsSuccess: true);
        if (IsInstanceMissing(result))
        {
            return false;
        }

        return result.exitCode == 0;
    }

    private static bool IsInstanceMissing((int exitCode, string output) result)
    {
        if (result.exitCode != 0)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(result.output))
        {
            return false;
        }

        var normalized = result.output.ToLowerInvariant();
        return normalized.Contains("doesn't exist") ||
               normalized.Contains("does not exist") ||
               normalized.Contains("not exist") ||
               normalized.Contains("was not found");
    }

    private static bool TryResolveExecutable(out string? path)
    {
        var candidates = new List<string>();
        void AddCandidates(string? basePath)
        {
            if (string.IsNullOrWhiteSpace(basePath) || !Directory.Exists(basePath))
            {
                return;
            }

            try
            {
                foreach (var directory in Directory.EnumerateDirectories(basePath))
                {
                    candidates.Add(Path.Combine(directory, "Tools", "Binn", "SqlLocalDB.exe"));
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Ignore directories that require elevated permissions.
            }

            candidates.Add(Path.Combine(basePath, "Tools", "Binn", "SqlLocalDB.exe"));
        }

        AddCandidates(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        AddCandidates(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        AddCandidates(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft SQL Server"));
        AddCandidates(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft SQL Server"));

        path = candidates.FirstOrDefault(File.Exists);
        return path is not null;
    }

    private static (int exitCode, string output) RunLocalDbCommand(string arguments, bool treatNotFoundAsSuccess = false)
    {
        var executable = _localDbExecutable ?? throw new InvalidOperationException("SqlLocalDB.exe is not installed.");
        var startInfo = new ProcessStartInfo(executable, arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start SqlLocalDB.exe.");
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (!treatNotFoundAsSuccess && process.ExitCode != 0)
        {
            throw new InvalidOperationException($"SqlLocalDB command '{arguments}' failed with exit code {process.ExitCode}: {output}");
        }

        return (process.ExitCode, output);
    }

    private static void DownloadAndInstall()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"SqlLocalDB_{Guid.NewGuid():N}.msi");
        using var client = new HttpClient();
        var payload = client.GetByteArrayAsync("https://aka.ms/sqllocaldb").GetAwaiter().GetResult();
        File.WriteAllBytes(tempFile, payload);

        try
        {
            var startInfo = new ProcessStartInfo("msiexec.exe", $"/i \"{tempFile}\" IACCEPTSQLLOCALDBLICENSETERMS=YES /qn /norestart")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start msiexec.");
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"SqlLocalDB installer exited with code {process.ExitCode}.");
            }
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }
}
