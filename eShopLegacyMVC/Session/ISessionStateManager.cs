using eShopLegacy.Models;
using Microsoft.AspNetCore.Http;

namespace eShopLegacyMVC.Session;

public interface ISessionStateManager
{
    Task<SessionState> LoadAsync(ISession session, CancellationToken cancellationToken);

    Task<SessionMetadata> EnsureMetadataAsync(ISession session, CancellationToken cancellationToken);

    Task SaveDemoItemAsync(ISession session, SessionDemoModel demoItem, CancellationToken cancellationToken);
}
