using System;

namespace eShopLegacyMVC.Session;

public sealed record SessionMetadata(string MachineName, DateTimeOffset SessionStartTimeUtc);
