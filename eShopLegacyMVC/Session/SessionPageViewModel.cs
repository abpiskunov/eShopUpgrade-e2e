#nullable enable
using System;
using eShopLegacy.Models;

namespace eShopLegacyMVC.Session;

public sealed class SessionPageViewModel
{
    public SessionPageViewModel(string machineName, DateTimeOffset sessionStartTimeUtc, SessionDemoModel? demoItem)
    {
        MachineName = machineName;
        SessionStartTimeUtc = sessionStartTimeUtc;
        DemoItem = demoItem ?? new SessionDemoModel();
    }

    public string MachineName { get; }

    public DateTimeOffset SessionStartTimeUtc { get; }

    public SessionDemoModel DemoItem { get; }

    public static SessionPageViewModel FromState(SessionState state)
    {
        if (state == null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        return new SessionPageViewModel(state.Metadata.MachineName, state.Metadata.SessionStartTimeUtc, state.DemoItem ?? new SessionDemoModel());
    }
}
