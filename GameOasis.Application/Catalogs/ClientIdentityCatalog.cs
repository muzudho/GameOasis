namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;
using System.Text.Json;

/// <summary>Persistent client identity catalog use cases and legacy entry migration.</summary>
public sealed class ClientIdentityCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };
    private readonly ICatalogDocumentStore _store;
    private readonly CatalogPasswordStore _passwords;
    private readonly bool _requiresPasswordMigration;

    private ClientIdentityCatalog(ICatalogDocumentStore store, CatalogPasswordStore passwords, string listPath,
        IReadOnlyList<ClientIdentityProfile> profiles, IReadOnlyList<EntryProfile> entries, bool entriesChanged,
        bool requiresPasswordMigration = false)
    {
        _store = store;
        _passwords = passwords;
        _requiresPasswordMigration = requiresPasswordMigration;
        ListPath = listPath;
        Profiles = profiles;
        EntryProfiles = entries;
        EntryProfilesChanged = entriesChanged;
    }

    public string ListPath { get; }
    public IReadOnlyList<ClientIdentityProfile> Profiles { get; }
    public IReadOnlyList<EntryProfile> EntryProfiles { get; }
    public bool EntryProfilesChanged { get; }

    public static ClientIdentityCatalog LoadFromDefaultLocation(
        ICatalogDocumentStore store, ICatalogPathProvider paths,
        IEnumerable<EntryProfile> entries, IEnumerable<EngineRegistration> engines,
        IReadOnlyDictionary<string, string> connectionNamesById,
        Func<string, (string LoginName, string LoginPass)?>? readLegacyIdentity = null)
    {
        var loaded = Load(store, paths.ClientIdentityListPath);
        var targets = loaded.Profiles.Select(profile => profile.Clone()).ToList();
        var entryProfiles = entries.Select(profile => profile.Clone()).ToList();
        var engineIds = engines.Select(engine => engine.Id).ToHashSet(StringComparer.Ordinal);
        var entriesChanged = false;
        foreach (var entry in entryProfiles)
        {
            var originalIds = entry.ClientIdentityProfileIds.ToArray();
            entry.ClientIdentityProfileIds = entry.ClientIdentityProfileIds
                .Where(id => targets.Any(target => string.Equals(target.Id, id, StringComparison.Ordinal)))
                .Distinct(StringComparer.Ordinal).ToList();
            EnsureClientIdentity(entry, targets, engineIds.Contains(entry.EngineProfileId) ? readLegacyIdentity : null);
            entriesChanged |= !originalIds.SequenceEqual(entry.ClientIdentityProfileIds, StringComparer.Ordinal);
        }

        var normalized = targets.Select(target => ClientIdentityProfilePolicy.Normalize(target, connectionNamesById)).ToList();
        var result = new ClientIdentityCatalog(store, loaded._passwords, loaded.ListPath, normalized, entryProfiles, entriesChanged);
        if (loaded._requiresPasswordMigration || !ClientIdentityProfilePolicy.ListsAreEqual(loaded.Profiles, normalized)) result.Save(normalized);
        return result;
    }

    public static ClientIdentityCatalog Load(ICatalogDocumentStore store, string listPath)
    {
        var passwords = CatalogPasswordStore.Load(store, listPath);
        if (!store.Exists(listPath)) return new(store, passwords, listPath, [], [], false);
        var json = store.ReadAllText(listPath);
        var profiles = (JsonSerializer.Deserialize<ClientIdentityProfileList>(json, JsonOptions)?.Targets ?? [])
            .Select(profile => ClientIdentityProfilePolicy.Normalize(profile)).ToList();
        foreach (var profile in profiles)
            profile.LoginPass = passwords.Resolve(profile.Id, profile.LoginPass);
        CatalogPasswordStore.RemoveLegacyPassword(json, "loginPass", out var requiresPasswordMigration);
        return new(store, passwords, listPath, profiles, [], false, requiresPasswordMigration);
    }

    public void Save(IEnumerable<ClientIdentityProfile> profiles)
    {
        var list = profiles.Select(profile => ClientIdentityProfilePolicy.Normalize(profile)).ToList();
        var metadata = list.Select(profile => new
        {
            profile.Id, profile.DisplayName, profile.ConnectionProfileId, profile.LoginName, profile.Comment,
        });
        var content = JsonSerializer.Serialize(new { Targets = metadata }, JsonOptions);
        _passwords.Save(list.Select(profile => KeyValuePair.Create(profile.Id, profile.LoginPass)),
            () => _store.WriteAllText(ListPath, content));
    }

    private static void EnsureClientIdentity(EntryProfile entry, ICollection<ClientIdentityProfile> targets,
        Func<string, (string LoginName, string LoginPass)?>? readLegacyIdentity)
    {
        if (targets.Any(target => entry.ClientIdentityProfileIds.Contains(target.Id, StringComparer.Ordinal))) return;
        var legacy = readLegacyIdentity?.Invoke(entry.EngineProfileId);
        var target = new ClientIdentityProfile
        {
            DisplayName = "Client Identity",
            LoginName = legacy?.LoginName ?? new(entry.Identifier.Where(character => !char.IsWhiteSpace(character)).ToArray()),
            LoginPass = legacy?.LoginPass ?? "",
        };
        targets.Add(target);
        entry.ClientIdentityProfileIds.Add(target.Id);
    }

    private sealed class ClientIdentityProfileList { public List<ClientIdentityProfile> Targets { get; set; } = []; }
}
