namespace KifuwarabeGo2026.GameOasis.Storage;

using System;
using System.IO;
using System.Text.Json.Nodes;
using System.Linq;
using System.Collections.Generic;
using global::GameOasis.Shared.Connectors;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Storage;

public static class LobbyProfileCloner
{
    /// <summary>Copies explicit user catalogs only; never copies live sessions, logs, or executable files.</summary>
    public static string Create(string sourceRoot, string profilesRoot,
        Func<ICatalogDocumentStore, string, IEngineRegistrationCatalog> loadEngineCatalog,
        IEnumerable<ConnectorProfileFile>? profileFiles = null)
    {
        var destination = Path.Combine(Path.GetFullPath(profilesRoot), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(destination);
        foreach (var relative in new[] { "Players/player-list.json", "Connectors/connector-list.json", "local-applications.local.json", "play-room-record-folders.local.json" })
        {
            var source = Path.Combine(sourceRoot, relative); if (!File.Exists(source)) continue;
            var target = Path.Combine(destination, relative); Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(source, target);
        }
        var documents = new FileCatalogDocumentStore();
        var sourceTargets = Path.Combine(sourceRoot, "Targets", "target-list.json");
        if (File.Exists(sourceTargets))
        {
            var targets = ClientIdentityCatalog.Load(documents, sourceTargets);
            ClientIdentityCatalog.Load(documents, Path.Combine(destination, "Targets", "target-list.json")).Save(targets.Profiles);
        }
        var engineFile = Path.Combine(sourceRoot, "GtpEngines", "gtp-engine-list.json");
        if (File.Exists(engineFile))
        {
            var target = Path.Combine(destination, "GtpEngines", "gtp-engine-list.json");
            loadEngineCatalog(documents, engineFile).CopyTo(target);
        }
        var settingsFile = Path.Combine(sourceRoot, "application-settings.json");
        var settings = File.Exists(settingsFile) ? JsonNode.Parse(File.ReadAllText(settingsFile))!.AsObject() : new JsonObject();
        foreach (var field in new[] { ("logRootDirectory", "Logs"), ("sgfSaveDirectory", "Records"), ("screenshotSaveDirectory", "Screenshots") })
        {
            var directory = Path.Combine(destination, field.Item2); Directory.CreateDirectory(directory);
            foreach (var key in settings.Select(pair => pair.Key).Where(key => key.Equals(field.Item1, StringComparison.OrdinalIgnoreCase)).ToArray()) settings.Remove(key);
            settings[field.Item1] = directory;
        }
        File.WriteAllText(Path.Combine(destination, "application-settings.json"), settings.ToJsonString());
        foreach (var profile in profileFiles ?? [])
        {
            if (!File.Exists(profile.SourcePath)) continue;
            var target=Path.GetFullPath(Path.Combine(destination,profile.RelativePath));
            if(Path.IsPathRooted(profile.RelativePath) || !target.StartsWith(Path.GetFullPath(destination)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Connector profile destination escapes the new lobby.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(profile.SourcePath,target);
        }
        return destination;
    }
}
