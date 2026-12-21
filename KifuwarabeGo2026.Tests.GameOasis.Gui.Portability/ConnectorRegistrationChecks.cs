namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Storage;
using KifuwarabeGo2026.LobbyGui.Application;

internal static class ConnectorRegistrationChecks
{
    public static void Run()
    {
        var directory = Path.Combine(Path.GetTempPath(), "GameOasis-connector-check-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "connector-list.json");
        var store = new FileConnectorRegistrationStore(path);
        try
        {
            var catalog = new ConnectorRegistrationCatalog(store, [CgosConnectorRegistration.BundledCgos]);
            Check(CgosConnectorRegistration.Find(catalog) is not null && catalog.Registrations.Count == 1, "First use registers bundled CGOS");
            var genericStore = new FileConnectorRegistrationStore(Path.Combine(directory, "generic-connectors.json"));
            var bundled = new ConnectorRegistration("fixture.bundled", "Bundled fixture", "Fixture");
            var generic = new ConnectorRegistrationCatalog(genericStore, [bundled]);
            Check(generic.Registrations.SequenceEqual([bundled]) && bundled.Transport == "game-oasis.fixture-stdio.v1",
                "A platform can provide its own bundled connector and protocol defaults");
            generic.Remove(bundled.Id);
            generic = new ConnectorRegistrationCatalog(genericStore, [bundled]);
            Check(generic.NextBundledRegistration == bundled && generic.Registrations.Count == 0,
                "Removed bundled connectors are available for explicit re-registration");
            generic.AddBundled(bundled.Id);
            generic.AddBundled(bundled.Id);
            Check(generic.Registrations.Count == 1 && generic.NextBundledRegistration is null,
                "Generic bundled registration is idempotent and the add action becomes unavailable");
            for (var i = 0; i < 20; i++)
            {
                catalog.AddBundled(CgosConnectorRegistration.CgosId);
                Check(catalog.Registrations.Count == 1, "Duplicate add is idempotent");
                catalog.Remove(CgosConnectorRegistration.CgosId);
                catalog.Remove(CgosConnectorRegistration.CgosId);
                catalog = new ConnectorRegistrationCatalog(store, [CgosConnectorRegistration.BundledCgos]);
                Check(CgosConnectorRegistration.Find(catalog) is null && catalog.Registrations.Count == 0, "Removal persists across restart");
                catalog.AddBundled(CgosConnectorRegistration.CgosId);
                catalog = new ConnectorRegistrationCatalog(store, [CgosConnectorRegistration.BundledCgos]);
                Check(CgosConnectorRegistration.Find(catalog) is not null && catalog.Registrations.Count == 1, "Re-add persists without duplicates");
            }
            var input = new LobbyHomeInputCoordinator(new LobbyNavigationController());
            input.SetCatalog(LobbyHomePresenter.Catalog.Where(item => item.Target != LobbyHomeTarget.OnlineMatch).ToArray());
            Check(input.Home.Catalog.Count == 3 && input.Activate(LobbyHomeTarget.OnlineMatch) == LobbyHomeAction.None,
                "Unregistered connector is hidden and cannot activate");
            input.SetCatalog(LobbyHomePresenter.Catalog);
            Check(input.Activate(LobbyHomeTarget.OnlineMatch) == LobbyHomeAction.OpenOnlineMatch, "Re-added connector opens existing CGOS flow");
            var failing = new ConnectorRegistrationCatalog(new FailingStore(), [CgosConnectorRegistration.BundledCgos]);
            try { failing.Remove(CgosConnectorRegistration.CgosId); throw new Exception("Expected failed save"); }
            catch (IOException) { }
            Check(CgosConnectorRegistration.Find(failing) is not null, "Failed save preserves current registration");
            var executable = Path.Combine(directory, "Connector.exe");
            var manifestPath = Path.Combine(directory, "connector.json");
            File.WriteAllText(executable, "not executed");
            var metadata = new { schemaVersion = 1, id = CgosConnectorRegistration.CgosId,
                displayName = "External CGOS", version = "1.0.0", executable = "Connector.exe",
                protocol = "CGOS", transport = "game-oasis.cgos-stdio.v1" };
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(metadata));
            var external = ConnectorManifestFile.LoadForExecutable(executable);
            Check(external.GameRecordFolders is null, "Legacy connector manifest does not publish record folders");
            store.Save([external]);
            catalog = new ConnectorRegistrationCatalog(store, [CgosConnectorRegistration.BundledCgos]);
            Check(catalog.Registrations.Single().UpdateSource == CgosConnectorRegistration.BundledCgos.UpdateSource,
                "A legacy registration inherits update metadata from the supplied bundled definition");
            catalog.Register(external);
            catalog.Register(external);
            catalog = new ConnectorRegistrationCatalog(store, [CgosConnectorRegistration.BundledCgos]);
            Check(catalog.Registrations.Count == 1 && CgosConnectorRegistration.Find(catalog)!.ExecutablePath == executable,
                "External executable survives reload and updates by stable ID");
            Check(catalog.NextBundledRegistration is null, "A registered external CGOS package suppresses the bundled add action");
            Check(catalog.GetLogFolders(directory).Single().EndsWith(Path.Combine(directory, "Cgos"), StringComparison.Ordinal),
                "Legacy bundled connector registrations retain the declared log folder");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(metadata).Replace("Connector.exe", "../Connector.exe"));
            try { _ = ConnectorManifestFile.LoadForExecutable(executable); throw new Exception("Expected traversal rejection"); }
            catch (InvalidDataException) { }
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(metadata).Replace("\"schemaVersion\":1", "\"schemaVersion\":99"));
            try { _ = ConnectorManifestFile.LoadForExecutable(executable); throw new Exception("Expected schema rejection"); }
            catch (InvalidDataException) { }
            var moduleMetadata = new { schemaVersion = 1, id = "io.github.gameoasis.connectors.fixture",
                displayName = "Fixture Connector", version = "1.0.0", executable = "Connector.exe",
                protocol = "FIXTURE", transport = "game-oasis.fixture-stdio.v1",
                gameRecordFolders = new { file = "records.json" }, logFolder = "FixtureLogs" };
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(moduleMetadata));
            var module = ConnectorManifestFile.LoadForExecutable(executable);
            File.WriteAllText(Path.Combine(directory, "records.json"),
                """{"schemaVersion":1,"folders":[{"id":"default","label":"Local","directory":"matches"}]}""");
            Check(module.GameRecordFolders?.Read(module.ManifestPath, directory).Single().Directory == Path.Combine(directory, "matches"),
                "Connector can publish a record folder through an adjacent JSON file");
            catalog.Register(module);
            catalog = new ConnectorRegistrationCatalog(store, [CgosConnectorRegistration.BundledCgos]);
            Check(catalog.Registrations.FirstOrDefault(item=>item.Protocol=="FIXTURE")?.ExecutablePath == executable && catalog.Registrations.Count == 2,
                "External manifest registers alongside CGOS and persists");
            Check(catalog.GetLogFolders(directory).Any(item => item.EndsWith(Path.Combine(directory, "FixtureLogs"), StringComparison.Ordinal)),
                "A new protocol can declare its log folder without lobby changes");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(moduleMetadata).Replace("FixtureLogs", "../outside"));
            try { _ = ConnectorManifestFile.LoadForExecutable(executable); throw new Exception("Expected log folder traversal rejection"); }
            catch (InvalidDataException) { }
            var moduleCard = new LobbyHomeItem(LobbyHomeTarget.Connector, "FIXTURE", "FIXTURE", LobbyHomeAccent.Formal);
            input.SetCatalog(LobbyHomePresenter.Catalog.Append(moduleCard).ToArray());
            Check(input.Activate(LobbyHomeTarget.Connector) == LobbyHomeAction.OpenConnector,
                "Registered External card opens external screen");
            input.SetCatalog(LobbyHomePresenter.Catalog);
            Check(input.Activate(LobbyHomeTarget.Connector) == LobbyHomeAction.None,
                "Removed External card cannot activate");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(moduleMetadata).Replace("game-oasis.fixture-stdio.v1", "game-oasis.cgos-stdio.v1"));
            try { _ = ConnectorManifestFile.LoadForExecutable(executable); throw new Exception("Expected transport mismatch rejection"); }
            catch (InvalidDataException) { }
            File.Delete(manifestPath);
            try { _ = ConnectorManifestFile.LoadForExecutable(executable); throw new Exception("Expected missing manifest rejection"); }
            catch (FileNotFoundException) { }
            File.Delete(executable);
            var text = "{invalid";
            File.WriteAllText(path, text);
            try { _ = new ConnectorRegistrationCatalog(store, [CgosConnectorRegistration.BundledCgos]); throw new Exception("Expected malformed document failure"); }
            catch (JsonException) { }
            Check(File.ReadAllText(path) == text, "Malformed existing catalog is not silently replaced");
        }
        finally
        {
            if (!Path.GetFullPath(directory).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(directory).StartsWith("GameOasis-connector-check-",StringComparison.Ordinal)) throw new IOException("Unexpected test directory");
            if (Directory.Exists(directory)) Directory.Delete(directory,true);
        }
    }

    private static void Check(bool condition, string message)
    { if (!condition) throw new InvalidOperationException("Connector registration: " + message); }
    private sealed class FailingStore : IConnectorRegistrationStore
    {
        public IReadOnlyList<ConnectorRegistration>? Load() => new[] { CgosConnectorRegistration.BundledCgos };
        public void Save(IReadOnlyList<ConnectorRegistration> registrations) => throw new IOException("fixture save failed");
    }
}
