namespace KifuwarabeGo2026.LobbyGui.Application;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.LobbyEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

/// <summary>ロビーの表示状態と利用者コマンドを描画ループから分離します。</summary>
public sealed class LobbyGuiController : ILobbyGuiCommands
{
    public KifuwarabeGo2026.GameOasis.Application.Catalogs.ConnectorRegistrationCatalog? Connectors { get; }
    private readonly ILobbyEngine _engine;
    private readonly string _applicationSettingsPath;
    private readonly Func<string?> _communicationWarningProvider;
    private readonly object _catalogSaveGate = new();
    private LobbyParticipationCatalogs? _participationCatalogs;

    public LobbyGuiController(
        ILobbyEngine engine,
        string applicationSettingsPath,
        Func<string?>? communicationWarningProvider = null,
        KifuwarabeGo2026.GameOasis.Application.Catalogs.ConnectorRegistrationCatalog? connectors = null)
    {
        Connectors = connectors;
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _applicationSettingsPath = applicationSettingsPath ?? throw new ArgumentNullException(nameof(applicationSettingsPath));
        _communicationWarningProvider = communicationWarningProvider ?? (() => null);
    }

    public LobbyViewState LoadViewState()
    {
        lock (_catalogSaveGate)
        {
            var state = _engine.LoadState();
            var catalogs = new LobbyParticipationCatalogs(CloneEngines(state.Engines), CloneEntries(state.Entries), CloneIdentities(state.ClientIdentities));
            Volatile.Write(ref _participationCatalogs, catalogs);
            return new LobbyViewState(
                CloneEngines(catalogs.Engines), CloneEntries(catalogs.Entries), CloneIdentities(catalogs.ClientIdentities),
                _applicationSettingsPath, state.EngineListPath, state.DuplicateEngineIdsRepaired, _communicationWarningProvider());
        }
    }

    private LobbyParticipationCatalogs CurrentCatalogs => Volatile.Read(ref _participationCatalogs)
        ?? throw new InvalidOperationException("Load the lobby catalog before using it.");

    public IReadOnlyList<EngineRegistration> GetEngineRegistrations() => CloneEngines(CurrentCatalogs.Engines);
    public IReadOnlyList<EntryProfile> GetEntries() => CloneEntries(CurrentCatalogs.Entries);
    public IReadOnlyList<ClientIdentityProfile> GetClientIdentities() => CloneIdentities(CurrentCatalogs.ClientIdentities);

    public LobbyParticipationCatalogs CaptureParticipationCatalogs()
    {
        var catalogs = CurrentCatalogs;
        return new(CloneEngines(catalogs.Engines), CloneEntries(catalogs.Entries), CloneIdentities(catalogs.ClientIdentities));
    }

    public void SaveEngines(IEnumerable<EngineRegistration> profiles, EngineRegistrationCopy? copy = null)
    {
        var snapshot = CloneEngines(profiles);
        lock (_catalogSaveGate)
        {
            var current = CurrentCatalogs;
            _engine.SaveEngines(snapshot, copy);
            Volatile.Write(ref _participationCatalogs, current with { Engines = snapshot });
        }
    }

    public void SaveEntries(IEnumerable<EntryProfile> profiles)
    {
        var snapshot = profiles.Select(EntryProfilePolicy.Normalize).ToArray();
        lock (_catalogSaveGate)
        {
            var current = CurrentCatalogs;
            _engine.SaveEntries(snapshot);
            Volatile.Write(ref _participationCatalogs, current with { Entries = snapshot });
        }
    }

    public void SaveClientIdentities(IEnumerable<ClientIdentityProfile> profiles)
    {
        var snapshot = profiles.Select(profile => ClientIdentityProfilePolicy.Normalize(profile)).ToArray();
        lock (_catalogSaveGate)
        {
            var current = CurrentCatalogs;
            _engine.SaveClientIdentities(snapshot);
            Volatile.Write(ref _participationCatalogs, current with { ClientIdentities = snapshot });
        }
    }

    public void SaveEntriesAndClientIdentities(IEnumerable<EntryProfile> entries, IEnumerable<ClientIdentityProfile> clientIdentities)
    {
        var entrySnapshot = entries.Select(EntryProfilePolicy.Normalize).ToArray();
        var identitySnapshot = clientIdentities.Select(profile => ClientIdentityProfilePolicy.Normalize(profile)).ToArray();
        lock (_catalogSaveGate)
        {
            var current = CurrentCatalogs;
            try
            {
                _engine.SaveEntriesAndClientIdentities(entrySnapshot, identitySnapshot);
                Volatile.Write(ref _participationCatalogs, current with { Entries = entrySnapshot, ClientIdentities = identitySnapshot });
            }
            catch
            {
                // A paired save may have persisted the identities before failing on the entries.
                // Refresh from storage when possible, while preserving the original error for the editor.
                try { LoadViewState(); }
                catch (Exception) { }
                throw;
            }
        }
    }

    /// <summary>Persists a protocol observation against the current registered executable fingerprint.</summary>
    public EngineRegistration? ConfirmEngineProtocol(string engineId, string protocol, string fingerprint)
    {
        lock (_catalogSaveGate)
        {
            var registrations = CloneEngines(CurrentCatalogs.Engines);
            var profile = registrations.FirstOrDefault(item => item.Id == engineId);
            if (profile is null || profile.GetLaunchConfiguration().GetFingerprint() != fingerprint) return null;
            if (global::GameOasis.Shared.LocalApplications.LocalApplicationEngineProtocolService.IsValidProtocolId(protocol.ToLowerInvariant()) &&
                !EngineProtocolConfirmations.Contains(protocol, fingerprint))
                EngineProtocolConfirmations.Record(protocol, fingerprint);
            if (profile.VerifiedEngineProtocols?.GetValueOrDefault(protocol) != fingerprint)
            {
                (profile.VerifiedEngineProtocols ??= new())[protocol] = fingerprint;
                SaveEngines(registrations);
            }
            return profile.ToRegistration();
        }
    }

    private static EngineRegistration[] CloneEngines(IEnumerable<EngineRegistration> profiles) => profiles.Select(profile => profile.ToRegistration()).ToArray();
    private static EntryProfile[] CloneEntries(IEnumerable<EntryProfile> profiles) => profiles.Select(profile => profile.Clone()).ToArray();
    private static ClientIdentityProfile[] CloneIdentities(IEnumerable<ClientIdentityProfile> profiles) => profiles.Select(profile => profile.Clone()).ToArray();
}
