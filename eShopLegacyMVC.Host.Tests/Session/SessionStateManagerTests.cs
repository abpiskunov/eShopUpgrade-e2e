using System.Text;
using eShopLegacy.Models;
using eShopLegacyMVC.Session;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Session;

[TestClass]
public sealed class SessionStateManagerTests
{
    [TestMethod]
    public async Task InitialMetadataIsLosslessAndNotReplacedByAnotherInstance()
    {
        var session = new InMemorySession();
        var initial = await CreateManager("first").LoadAsync(session, default);
        Assert.IsNull(initial.DemoItem);
        Assert.AreEqual("first", initial.Metadata.MachineName);
        Assert.AreEqual(TimeSpan.Zero, initial.Metadata.SessionStartTimeUtc.Offset);

        var reloaded = await CreateManager("second").LoadAsync(session, default);
        Assert.AreEqual(initial.Metadata, reloaded.Metadata);
    }

    [DataTestMethod]
    [DataRow(null, null)]
    [DataRow(int.MinValue, "quotes \" <tag> & non-ASCII \u00e9")]
    [DataRow(int.MaxValue, "")]
    public async Task DemoItemJsonRoundTrips(int? number, string? text)
    {
        var session = new InMemorySession();
        var manager = CreateManager("first");
        await manager.SaveDemoItemAsync(session, new SessionDemoModel
        {
            IntSessionItem = number,
            StringSessionItem = text
        }, default);
        var state = await manager.LoadAsync(session, default);
        Assert.IsNotNull(state.DemoItem);
        Assert.AreEqual(number, state.DemoItem.IntSessionItem);
        Assert.AreEqual(text, state.DemoItem.StringSessionItem);
    }

    [DataTestMethod]
    [DataRow("SessionDemoItem", "{ invalid json")]
    [DataRow("SessionDemoItem", "null")]
    [DataRow("SessionDemoItem", "{\"intSessionItem\":\"invalid\"}")]
    [DataRow("SessionMetadata", "{}")]
    [DataRow("SessionMetadata", "null")]
    [DataRow("SessionMetadata", "{\"machineName\":\"node\",\"sessionStartTimeUtc\":\"invalid\"}")]
    public async Task CorruptedStoredValuesAreNotDefaulted(string key, string payload)
    {
        var session = new InMemorySession();
        session.SetRaw(key, Encoding.UTF8.GetBytes(payload));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => CreateManager("node").LoadAsync(session, default));
    }

    private static SessionStateManager CreateManager(string name) =>
        new(NullLogger<SessionStateManager>.Instance, new FixedMachineNameProvider(name), TimeProvider.System);

    private sealed class FixedMachineNameProvider(string name) : IMachineNameProvider
    {
        public string GetMachineName() => name;
    }
}
