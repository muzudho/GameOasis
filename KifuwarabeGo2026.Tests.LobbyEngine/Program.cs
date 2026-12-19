using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;
using KifuwarabeGo2026.LobbyEngine;
using KifuwarabeGo2026.LobbyEngine.JsonLines;
using System.Diagnostics;

var documents = new MemoryDocumentStore();
var paths = new TestCatalogPaths();
var connections = new MemoryCgosConnectionStore([
    new CgosConnectionProfile("Practice", "example.test", 6809, "1", "Test")
    {
        Id = "practice",
    },
]);
var defaults = new[]
{
    new GtpEngineProfile
    {
        Id = "engine-1",
        DisplayName = "Test Engine",
        ExecutablePath = "engine.exe",
        DefaultCgosLoginName = "test-login",
        DefaultCgosPlainTextPassword = "fixture-only",
        GuiOptions = new() { ["Threads"] = "3" },
    },
};

IReadOnlyDictionary<string, string> ReadConnectionNames() => CgosConnectionCatalog.Load(connections).Profiles.ToDictionary(profile => profile.Id, profile => profile.DisplayName);
EngineCatalog<GtpEngineProfile>? goCatalog = null;
IEngineRegistrationCatalog LoadCatalog() => goCatalog = EngineCatalog<GtpEngineProfile>.LoadFromDefaultLocation(
    documents, paths.EngineListPath, null, defaults, "/release", GoEngineCatalogFormat.Instance);
(string LoginName, string LoginPass)? ReadLegacyIdentity(string id) =>
    goCatalog?.Profiles.FirstOrDefault(profile => profile.Id == id) is { } profile
        ? (profile.DefaultCgosLoginName, profile.DefaultCgosPlainTextPassword) : null;
var engine = new InProcessLobbyEngine(documents, paths, ReadConnectionNames, LoadCatalog, ReadLegacyIdentity);
var state = engine.LoadState();
Require(state.Engines.Count == 1 && state.Engines[0].Id == "engine-1" && state.Engines[0].GetType() == typeof(EngineRegistration),
    "Release defaults must reach ILobbyEngine as neutral registrations.");
Require(state.Entries.Any(entry => entry.Kind == EntryProfileKind.Computer && entry.EngineProfileId == "engine-1"), "A computer entry must be composed from the engine catalog.");
Require(state.ClientIdentities.Any(identity => identity.LoginName == "test-login" && identity.LoginPass == "fixture-only"),
    "The legacy provider must preserve the client identity migration without exposing Go participation fields in registrations.");
Require(ReadConnectionNames().ContainsKey("practice"), "CGOS connections must load through the settings adapter.");
Require(state.EngineListPath == paths.EngineListPath, "The GUI must receive the engine settings path as display state.");

var repositoryRoot = FindRepositoryRoot();
var hostPath = Path.Combine(repositoryRoot, "KifuwarabeGo2026.LobbyEngine.JsonLinesHost", "bin", "Release", "net8.0",
    OperatingSystem.IsWindows() ? "KifuwarabeGo2026.LobbyEngine.JsonLinesHost.exe" : "KifuwarabeGo2026.LobbyEngine.JsonLinesHost");
Require(File.Exists(hostPath), $"Lobby JSON Lines host must be built: {hostPath}");
var protocolTestDirectory = Path.Combine(Path.GetTempPath(), "kifuwarabe-lobby-jsonlines-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(protocolTestDirectory);
try
{
    var remoteEntryPath = Path.Combine(protocolTestDirectory, "player-list.json");
    File.WriteAllText(remoteEntryPath,
        """{"players":[{"id":"remote-entry","displayName":"Remote Player","identifier":"remote","kind":"human","engineProfileId":"","targetProfileIds":[]}]}""");
    var remoteEngine = new JsonLinesLobbyEngine(
        () => new ProcessStartInfo(hostPath) { ArgumentList = { "--entry-list", remoteEntryPath } },
        engine,
        TimeSpan.FromSeconds(5));
    var remoteState = remoteEngine.LoadState();
    Require(remoteState.Entries.Count == 1 && remoteState.Entries[0].Id == "remote-entry" && remoteEngine.CommunicationWarning is null,
        "Registered entries must make a real JSON Lines round trip through the lobby child process.");

    var failedEngine = new JsonLinesLobbyEngine(
        () => new ProcessStartInfo(Path.Combine(protocolTestDirectory, "missing-host.exe")), engine, TimeSpan.FromMilliseconds(200));
    var recoveredState = failedEngine.LoadState();
    Require(recoveredState.Entries.Count == state.Entries.Count && failedEngine.CommunicationWarning is not null,
        "A lobby host failure must recover through the in-process engine without terminating the GUI path.");
}
finally
{
    Directory.Delete(protocolTestDirectory, recursive: true);
}

var changedEngines = state.Engines.Select(profile => profile.ToRegistration()).ToArray();
changedEngines[0].DisplayName = "Changed Engine";
changedEngines[0].Arguments = "--updated";
engine.SaveEngines(changedEngines);
var duplicate = changedEngines[0].ToRegistration();
duplicate.Id = "engine-copy";
engine.SaveEngines([changedEngines[0], duplicate], new("engine-1", duplicate.Id));
engine.SaveEngines([changedEngines[0], duplicate], new("engine-1", duplicate.Id));
var saved = GoEngineCatalog.Load(documents, paths.EngineListPath).Profiles;
Require(saved.Count == 2 && saved.All(profile => profile.GuiOptions["Threads"] == "3" && profile.DefaultCgosPlainTextPassword == "fixture-only"),
    "Editing or duplicating a neutral registration must preserve its legacy participation data and private password.");
var participation = defaults[0].Clone();
participation.GuiOptions["Threads"] = "5";
GoEngineCatalog.SaveParticipationProfiles(documents, paths.EngineListPath, [participation]);
saved = GoEngineCatalog.Load(documents, paths.EngineListPath).Profiles;
Require(saved.Count == 2 && saved[0].Arguments == "--updated" && saved[0].GuiOptions["Threads"] == "5" && saved[1].GuiOptions["Threads"] == "3",
    "A participation update must preserve the latest registrations and unrelated settings.");
engine.SaveEngines(changedEngines);
Require(GoEngineCatalog.Load(documents, paths.EngineListPath).Profiles.Count == 1,
    "Deleting a registration through the common interface must remove it from the compatibility catalog.");
var changedEntries = state.Entries.Select(profile => profile.Clone()).ToArray();
changedEntries[0].DisplayName = "Changed Player";
var changedTargets = state.ClientIdentities.Select(profile => profile.Clone()).ToArray();
changedTargets[0].DisplayName = "Changed Identity";
engine.SaveEntriesAndClientIdentities(changedEntries, changedTargets);
CgosConnectionCatalog.Load(connections).Save([
    new CgosConnectionProfile("Local", "localhost", 6810, "2", "Changed") { Id = "local" },
]);

var reloaded = new InProcessLobbyEngine(documents, paths, ReadConnectionNames, LoadCatalog, ReadLegacyIdentity).LoadState();
Require(reloaded.Engines[0].DisplayName == "Changed Engine", "Engine changes must survive a new lobby engine instance.");
Require(reloaded.Entries.Any(entry => entry.DisplayName == "Changed Player"), "Entry changes must survive a new lobby engine instance.");
Require(reloaded.ClientIdentities.Any(target => target.DisplayName == "Changed Identity"), "Client identity changes must survive a new lobby engine instance.");
Require(ReadConnectionNames().ContainsKey("local"), "CGOS changes must survive a new lobby engine instance.");

var unloaded = new InProcessLobbyEngine(new MemoryDocumentStore(), paths, ReadConnectionNames, LoadCatalog);
var rejectedBeforeLoad = false;
try { unloaded.SaveEngines(defaults.Select(profile => profile.ToRegistration())); }
catch (InvalidOperationException) { rejectedBeforeLoad = true; }
Require(rejectedBeforeLoad, "Save before LoadState must be rejected deterministically.");

var neutralDocuments = new MemoryDocumentStore();
IEngineRegistrationCatalog LoadNeutralCatalog() => EngineCatalog<EngineRegistration>.LoadFromDefaultLocation(
    neutralDocuments, paths.EngineListPath, null, [new EngineRegistration { Id = "neutral", ExecutablePath = "neutral.exe" }],
    "/release", EngineRegistrationCatalogFormat.Instance);
var neutralLobby = new InProcessLobbyEngine(neutralDocuments, paths, () => new Dictionary<string, string>(), LoadNeutralCatalog);
var neutralState = neutralLobby.LoadState();
neutralState.Engines[0].DisplayName = "Neutral engine";
neutralLobby.SaveEngines(neutralState.Engines);
Require(neutralLobby.LoadState().Engines.Single().DisplayName == "Neutral engine", "The lobby must operate with a native neutral catalog and no Go format.");

Console.WriteLine("PASS: ILobbyEngine loaded and saved lobby catalogs without GUI or MonoGame dependencies.");

static string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "KifuwarabeGo2026.slnx"))) return directory.FullName;
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("Repository root was not found.");
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

file sealed class MemoryDocumentStore : ICatalogDocumentStore
{
    private readonly Dictionary<string, string> _documents = new(StringComparer.Ordinal);
    public bool Exists(string path) => _documents.ContainsKey(path);
    public string ReadAllText(string path) => _documents[path];
    public void WriteAllText(string path, string content) => _documents[path] = content;
}

file sealed class TestCatalogPaths : ICatalogPathProvider
{
    public string EngineListPath => "/data/gtp-engines.json";
    public string EntryListPath => "/data/entries.json";
    public string ClientIdentityListPath => "/data/client-identities.json";
}

file sealed class MemoryCgosConnectionStore(IReadOnlyList<CgosConnectionProfile> profiles) : ICgosConnectionProfileStore
{
    private IReadOnlyList<CgosConnectionProfile> _profiles = profiles;
    public string ListPath => "/data/application-settings.json";
    public IReadOnlyList<CgosConnectionProfile> Load() => _profiles;
    public void Save(IEnumerable<CgosConnectionProfile> values) => _profiles = values.ToArray();
}
