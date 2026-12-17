#nullable enable
using System;
using System.Text.Json;
using eShopLegacy.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace eShopLegacyMVC.Session;

internal sealed class SessionStateManager : ISessionStateManager
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly ILogger<SessionStateManager> _logger;
    private readonly IMachineNameProvider _machineNameProvider;
    private readonly TimeProvider _timeProvider;

    public SessionStateManager(ILogger<SessionStateManager> logger, IMachineNameProvider machineNameProvider, TimeProvider timeProvider)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _machineNameProvider = machineNameProvider ?? throw new ArgumentNullException(nameof(machineNameProvider));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<SessionState> LoadAsync(ISession session, CancellationToken cancellationToken)
    {
        var metadata = await EnsureMetadataAsync(session, cancellationToken).ConfigureAwait(false);
        var demoItem = await ReadDemoItemAsync(session, cancellationToken).ConfigureAwait(false);
        return new SessionState(metadata, demoItem);
    }

    public async Task<SessionMetadata> EnsureMetadataAsync(ISession session, CancellationToken cancellationToken)
    {
        var resolvedSession = EnsureSessionAvailable(session);
        await resolvedSession.LoadAsync(cancellationToken).ConfigureAwait(false);

        var (existing, hasEntry) = ReadEntry<SessionMetadata>(resolvedSession, SessionKeys.Metadata);
        if (hasEntry)
        {
            return ValidateMetadata(existing);
        }

        var newMetadata = new SessionMetadata(_machineNameProvider.GetMachineName(), _timeProvider.GetUtcNow());
        resolvedSession.Set(SessionKeys.Metadata, JsonSerializer.SerializeToUtf8Bytes(newMetadata, SerializerOptions));
        await resolvedSession.CommitAsync(cancellationToken).ConfigureAwait(false);

        return newMetadata;
    }

    public async Task SaveDemoItemAsync(ISession session, SessionDemoModel demoItem, CancellationToken cancellationToken)
    {
        var resolvedSession = EnsureSessionAvailable(session);
        await resolvedSession.LoadAsync(cancellationToken).ConfigureAwait(false);

        ArgumentNullException.ThrowIfNull(demoItem);
        var payload = JsonSerializer.SerializeToUtf8Bytes(demoItem, SerializerOptions);
        resolvedSession.Set(SessionKeys.DemoItem, payload);

        await resolvedSession.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<SessionDemoModel?> ReadDemoItemAsync(ISession session, CancellationToken cancellationToken)
    {
        var resolvedSession = EnsureSessionAvailable(session);
        await resolvedSession.LoadAsync(cancellationToken).ConfigureAwait(false);
        var (value, hasEntry) = ReadEntry<SessionDemoModel>(resolvedSession, SessionKeys.DemoItem);
        if (!hasEntry)
        {
            return null;
        }

        if (value is null)
        {
            _logger.LogError("The session entry '{Key}' contains null instead of a demo item.", SessionKeys.DemoItem);
            throw new InvalidOperationException("Session entry 'SessionDemoItem' is corrupted.");
        }

        return value;
    }

    private static ISession EnsureSessionAvailable(ISession? session)
    {
        return session ?? throw new InvalidOperationException("Session state is not enabled for this request.");
    }

    private (T? Value, bool HasEntry) ReadEntry<T>(ISession session, string key)
    {
        if (!session.TryGetValue(key, out var buffer))
        {
            return (default, false);
        }

        try
        {
            return (JsonSerializer.Deserialize<T>(buffer, SerializerOptions), true);
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "The session entry '{Key}' is corrupted and cannot be parsed.", key);
            throw new InvalidOperationException($"Session entry '{key}' is corrupted.", exception);
        }
    }

    private SessionMetadata ValidateMetadata(SessionMetadata? metadata)
    {
        if (metadata is null || string.IsNullOrWhiteSpace(metadata.MachineName) || metadata.SessionStartTimeUtc == default)
        {
            _logger.LogError("Session metadata entry is corrupted: {@Metadata}", metadata);
            throw new InvalidOperationException("Session metadata entry is corrupted.");
        }

        return metadata;
    }
}
