using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal static class LegacyIdentityVerifierRunner
{
    private static readonly string RepoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    private static readonly string ProjectPath = Path.Combine(RepoRoot, "tools", "LegacyIdentityVerifier", "LegacyIdentityVerifier.csproj");

    public static async Task VerifyLegacyPasswordAsync(string connectionString, string userNameOrEmail, string password, CancellationToken cancellationToken = default)
    {
        var args = new[]
        {
            "run", "--project", ProjectPath, "--configuration", "Release",
            "--",
            "verify-password",
            "--connection", connectionString,
            "--user", userNameOrEmail,
            "--password", password
        };

        var result = await RunDotNetAsync(args, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Legacy verifier rejected password for '{userNameOrEmail}'. Exit {result.ExitCode}. Output:{Environment.NewLine}{result.Output}");
        }
    }

    public static async Task<string> CaptureSchemaFingerprintAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        var args = new[]
        {
            "run", "--project", ProjectPath, "--configuration", "Release",
            "--",
            "dump-schema",
            "--connection", connectionString
        };

        var result = await RunDotNetAsync(args, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Legacy verifier schema dump failed. Exit {result.ExitCode}. Output:{Environment.NewLine}{result.Output}");
        }

        return result.Output;
    }

    private static async Task<(int ExitCode, string Output)> RunDotNetAsync(string[] arguments, CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = RepoRoot
        };

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start dotnet process.");
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stdout.AppendLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stderr.AppendLine(e.Data);
            }
        };

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        var output = stdout.Append(stderr).ToString();
        return (process.ExitCode, output);
    }
}
