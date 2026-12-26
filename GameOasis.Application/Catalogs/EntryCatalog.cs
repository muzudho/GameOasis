namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Persistent entry catalog use cases, independent of physical storage and GUI.</summary>
public sealed class EntryCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
    private readonly ICatalogDocumentStore _store;

    private EntryCatalog(ICatalogDocumentStore store, string listPath, IReadOnlyList<EntryProfile> profiles)
    {
        _store = store;
        ListPath = listPath;
        Profiles = profiles;
    }

    public string ListPath { get; }
    public IReadOnlyList<EntryProfile> Profiles { get; }

    public static EntryCatalog LoadFromDefaultLocation(
        ICatalogDocumentStore store, ICatalogPathProvider paths, IEnumerable<EngineRegistration> engines)
    {
        var catalog = Load(store, paths.EntryListPath);
        var profiles = catalog.Profiles.Select(profile => profile.Clone()).ToList();
        if (profiles.Count == 0)
        {
            profiles.Add(new EntryProfile { DisplayName = "Black Player", Identifier = "Black Player" });
            profiles.Add(new EntryProfile { DisplayName = "White Player", Identifier = "White Player" });
        }

        foreach (var engine in engines)
        {
            if (profiles.Any(profile => profile.Kind == EntryProfileKind.Computer &&
                string.Equals(profile.EngineProfileId, engine.Id, StringComparison.Ordinal))) continue;
            var legacyMatches = profiles.Where(profile => profile.Kind == EntryProfileKind.Computer &&
                string.Equals(profile.DisplayName, engine.DisplayName, StringComparison.Ordinal) &&
                string.Equals(profile.Identifier, engine.DisplayName, StringComparison.Ordinal)).ToList();
            if (legacyMatches.Count > 0)
            {
                legacyMatches[0].EngineProfileId = engine.Id;
                foreach (var duplicate in legacyMatches.Skip(1)) profiles.Remove(duplicate);
                continue;
            }
            profiles.Add(new EntryProfile
            {
                DisplayName = engine.DisplayName,
                Identifier = engine.DisplayName,
                Kind = EntryProfileKind.Computer,
                EngineProfileId = engine.Id,
            });
        }

        var result = new EntryCatalog(store, catalog.ListPath, profiles);
        if (catalog.needsMigration || !EntryProfilePolicy.ListsAreEqual(catalog.Profiles, profiles)) result.Save(profiles);
        return result;
    }

    private bool needsMigration;

    public static EntryCatalog Load(ICatalogDocumentStore store, string listPath)
    {
        if (!store.Exists(listPath)) return new(store, listPath, []);
        var json = store.ReadAllText(listPath);
        var profiles = JsonSerializer.Deserialize<EntryProfileList>(json, JsonOptions)?.Players ?? [];
        var entries = profiles.Select(EntryProfilePolicy.Normalize).ToList();
        var migrated = MigratePresets(json, entries);
        return new(store, listPath, entries) { needsMigration = migrated };
    }

    // Read the old fields only at the catalog boundary. Never put them on the live entry.
    private sealed record LegacyPresets(EngineOptionPreset? LocalLeagueOptionPreset, EngineOptionPreset? RemoteMatchOptionPreset);
    private sealed record LegacyList(List<LegacyPresets> Players);

    private static bool MigratePresets(string json, List<EntryProfile> entries)
    {
        if (entries.Count == 0 || (!json.Contains("localLeagueOptionPreset", StringComparison.OrdinalIgnoreCase) &&
            !json.Contains("remoteMatchOptionPreset", StringComparison.OrdinalIgnoreCase))) return false;

        var old = JsonSerializer.Deserialize<LegacyList>(json, JsonOptions)!.Players;
        var ids = entries.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
        var names = entries.Select(entry => entry.DisplayName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < old.Count; index++)
        {
            var entry = entries[index];
            if (entry.Kind != EntryProfileKind.Computer || entry.OptionPreset is not null) continue;
            var (league, remote) = old[index];
            if (league is null && remote is null) continue;

            var localValues = league?.Options ?? entry.EngineOptionOverrides;
            var remoteValues = remote?.Options ?? entry.EngineOptionOverrides;
            if (localValues.Count == remoteValues.Count &&
                localValues.All(pair => remoteValues.TryGetValue(pair.Key, out var value) && value == pair.Value))
            {
                entry.OptionPreset = league ?? remote;
                continue;
            }

            // Connector modules restore by ID and identity. Old league setups resolve the split ID separately.
            var local = entry.Clone();
            var suffix = 1;
            local.Id = entry.Id + "-league";
            while (!ids.Add(local.Id)) local.Id = entry.Id + "-league-" + ++suffix;
            local.LegacyLeagueEntryId = entry.Id;
            local.OptionPreset = league;
            local.ClientIdentityProfileIds.Clear();
            local.DisplayName = UniqueName(entry.DisplayName + " (League)");
            entry.DisplayName = UniqueName(entry.DisplayName + " (Remote)");
            entry.OptionPreset = remote;
            entries.Add(local);
        }
        return true;

        string UniqueName(string name)
        {
            var candidate = name;
            for (var i = 2; !names.Add(candidate); i++) candidate = $"{name} {i}";
            return candidate;
        }
    }

    public void Save(IEnumerable<EntryProfile> profiles)
    {
        var list = profiles.Select(EntryProfilePolicy.Normalize).ToList();
        _store.WriteAllText(ListPath, JsonSerializer.Serialize(new EntryProfileList { Players = list }, JsonOptions));
    }

    private sealed class EntryProfileList { public List<EntryProfile> Players { get; set; } = []; }
}
