using System;
using System.IO;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionTestDirectories : IDisposable
{
    public SessionTestDirectories()
    {
        Root = Path.Combine(Path.GetTempPath(), "eshop-session-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        KeyRingPath = Path.Combine(Root, "keyring");
        Directory.CreateDirectory(KeyRingPath);
    }

    public string Root { get; }

    public string KeyRingPath { get; }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            try
            {
                Directory.Delete(Root, recursive: true);
            }
            catch
            {
                // Ignore best-effort cleanup failures.
            }
        }
    }
}
