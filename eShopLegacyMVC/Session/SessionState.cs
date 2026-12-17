#nullable enable
using eShopLegacy.Models;

namespace eShopLegacyMVC.Session;

public sealed record SessionState(SessionMetadata Metadata, SessionDemoModel? DemoItem);
