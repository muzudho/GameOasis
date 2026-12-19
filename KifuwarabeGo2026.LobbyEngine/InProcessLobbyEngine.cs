namespace KifuwarabeGo2026.LobbyEngine;

using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;
using KifuwarabeGo2026.GameOasis.Storage;

/// <summary>既存のApplicationとStorageを同一プロセス内で利用するロビーエンジンです。</summary>
public sealed class InProcessLobbyEngine : ILobbyEngine
{
    private readonly ICatalogDocumentStore _documentStore;
    private readonly ICatalogPathProvider _paths;
    private readonly Func<IReadOnlyDictionary<string, string>> _readConnectionNames;
    private readonly Func<IEngineRegistrationCatalog> _loadEngineCatalog;
    private readonly Func<string, (string LoginName, string LoginPass)?>? _readLegacyIdentity;
    private IEngineRegistrationCatalog? _engineCatalog;
    private EntryCatalog? _entryCatalog;
    private ClientIdentityCatalog? _clientIdentityCatalog;

    public InProcessLobbyEngine(
        ICatalogDocumentStore documentStore,
        ICatalogPathProvider paths,
        Func<IReadOnlyDictionary<string, string>> readConnectionNames,
        Func<IEngineRegistrationCatalog> loadEngineCatalog,
        Func<string, (string LoginName, string LoginPass)?>? readLegacyIdentity = null)
    {
        _documentStore = documentStore ?? throw new ArgumentNullException(nameof(documentStore));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _readConnectionNames = readConnectionNames ?? throw new ArgumentNullException(nameof(readConnectionNames));
        _loadEngineCatalog = loadEngineCatalog ?? throw new ArgumentNullException(nameof(loadEngineCatalog));
        _readLegacyIdentity = readLegacyIdentity;
    }

    public static InProcessLobbyEngine CreateDefault(
        Func<IReadOnlyDictionary<string, string>> readConnectionNames,
        Func<IEngineRegistrationCatalog> loadEngineCatalog,
        Func<string, (string LoginName, string LoginPass)?>? readLegacyIdentity = null) =>
        new(
            CatalogDocumentStorage.Default,
            CatalogDocumentStorage.Paths,
            readConnectionNames,
            loadEngineCatalog, readLegacyIdentity);

    public LobbyState LoadState()
    {
        _engineCatalog = _loadEngineCatalog();
        var registrations = _engineCatalog.Registrations.Select(profile => profile.ToRegistration()).ToArray();
        _entryCatalog = EntryCatalog.LoadFromDefaultLocation(
            _documentStore,
            _paths,
            registrations);

        var connectionNamesById = _readConnectionNames();
        _clientIdentityCatalog = ClientIdentityCatalog.LoadFromDefaultLocation(
            _documentStore,
            _paths,
            _entryCatalog.Profiles,
            registrations,
            connectionNamesById, _readLegacyIdentity);

        if (_clientIdentityCatalog.EntryProfilesChanged)
            _entryCatalog.Save(_clientIdentityCatalog.EntryProfiles);

        return new LobbyState(
            registrations,
            _clientIdentityCatalog.EntryProfiles.Select(profile => profile.Clone()).ToArray(),
            _clientIdentityCatalog.Profiles.Select(profile => profile.Clone()).ToArray(),
            _engineCatalog.ListPath,
            _entryCatalog.ListPath,
            _clientIdentityCatalog.ListPath,
            _engineCatalog.DuplicateIdsRepaired);
    }

    public void SaveEngines(IEnumerable<EngineRegistration> profiles, EngineRegistrationCopy? copy = null) =>
        RequireLoaded(_engineCatalog, nameof(LoadState)).SaveRegistrations(profiles.Select(profile => profile.ToRegistration()).ToArray(), copy);

    public void SaveEntries(IEnumerable<EntryProfile> profiles) =>
        RequireLoaded(_entryCatalog, nameof(LoadState)).Save(Clone(profiles));

    public void SaveClientIdentities(IEnumerable<ClientIdentityProfile> profiles) =>
        RequireLoaded(_clientIdentityCatalog, nameof(LoadState)).Save(Clone(profiles));

    public void SaveEntriesAndClientIdentities(
        IEnumerable<EntryProfile> entries,
        IEnumerable<ClientIdentityProfile> clientIdentities)
    {
        // Targetを先に保存し、Entryが未保存のTargetを参照する瞬間を避けます。
        SaveClientIdentities(clientIdentities);
        SaveEntries(entries);
    }

    private static T RequireLoaded<T>(T? value, string loadMethod) where T : class =>
        value ?? throw new InvalidOperationException($"Call {loadMethod} before using the lobby engine.");

    private static EntryProfile[] Clone(IEnumerable<EntryProfile> profiles) =>
        profiles.Select(profile => profile.Clone()).ToArray();

    private static ClientIdentityProfile[] Clone(IEnumerable<ClientIdentityProfile> profiles) =>
        profiles.Select(profile => profile.Clone()).ToArray();
}
