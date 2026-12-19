namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;

/// <summary>Persistent GTP engine catalog use cases, independent of its physical storage.</summary>
public sealed class GtpEngineCatalog
{
    private readonly ICatalogDocumentStore _store;
    private readonly CatalogPasswordStore _passwords;

    private GtpEngineCatalog(ICatalogDocumentStore store, CatalogPasswordStore passwords, string listPath, IReadOnlyList<GtpEngineProfile> profiles,
        bool requiresSave = false, bool duplicateIdsRepaired = false)
    {
        _store = store;
        _passwords = passwords;
        ListPath = listPath;
        Profiles = profiles;
        RequiresSave = requiresSave;
        DuplicateIdsRepaired = duplicateIdsRepaired;
    }

    public string ListPath { get; }
    public IReadOnlyList<GtpEngineProfile> Profiles { get; }
    public bool RequiresSave { get; }
    public bool DuplicateIdsRepaired { get; }

    public static GtpEngineCatalog LoadFromDefaultLocation(
        ICatalogDocumentStore store,
        ICatalogPathProvider paths,
        IEnumerable<GtpEngineProfile> releaseDefaultProfiles,
        string releaseDefaultDirectory)
    {
        var listPath = paths.GtpEngineListPath;
        if (!store.Exists(listPath))
        {
            var defaults = releaseDefaultProfiles
                .Select(profile => GtpEngineProfilePolicy.Normalize(profile, releaseDefaultDirectory)).ToList();
            new GtpEngineCatalog(store, CatalogPasswordStore.Load(store, listPath), listPath, defaults).Save(defaults);
        }

        var catalog = Load(store, listPath);
        if (catalog.RequiresSave)
        {
            var duplicateIdsRepaired = catalog.DuplicateIdsRepaired;
            catalog.Save(catalog.Profiles);
            catalog = Load(store, listPath);
            if (duplicateIdsRepaired)
                catalog = new GtpEngineCatalog(store, catalog._passwords, catalog.ListPath, catalog.Profiles,
                    catalog.RequiresSave, duplicateIdsRepaired: true);
        }
        catalog.SanitizeLegacyBackup();

        var developmentListPath = paths.FindDevelopmentGtpEngineListPath();
        if (developmentListPath is null) return catalog;
        var profiles = catalog.Profiles.ToList();
        var changed = false;
        foreach (var developmentDefault in Load(store, developmentListPath).Profiles.Take(1))
        {
            if (profiles.Any(profile => string.Equals(
                    profile.ExecutablePath, developmentDefault.ExecutablePath, StringComparison.OrdinalIgnoreCase))) continue;
            var imported = developmentDefault.Clone();
            if (profiles.Any(profile => string.Equals(profile.Id, imported.Id, StringComparison.Ordinal)))
                imported.Id = CreateUniqueId(profiles.Select(profile => profile.Id));
            profiles.Insert(0, imported);
            changed = true;
        }
        if (!changed) return catalog;
        catalog.Save(profiles);
        return Load(store, listPath);
    }

    public static GtpEngineCatalog Load(ICatalogDocumentStore store, string listPath)
    {
        var passwords = CatalogPasswordStore.Load(store, listPath);
        if (!store.Exists(listPath)) return new(store, passwords, listPath, []);
        var listDirectory = Path.GetDirectoryName(listPath) ?? AppContext.BaseDirectory;
        var json = store.ReadAllText(listPath);
        var result = GtpEngineCatalogDocumentCodec.Deserialize(json, listDirectory);
        foreach (var profile in result.Profiles)
            profile.DefaultCgosPlainTextPassword = passwords.Resolve(profile.Id, profile.DefaultCgosPlainTextPassword);
        CatalogPasswordStore.RemoveLegacyPassword(json, "defaultCgosPlainTextPassword", out var requiresPasswordMigration);
        return new(store, passwords, listPath, result.Profiles,
            result.RequiresSave || requiresPasswordMigration, result.DuplicateIdsRepaired);
    }

    public void Save(IEnumerable<GtpEngineProfile> profiles)
    {
        var listDirectory = Path.GetDirectoryName(ListPath) ?? AppContext.BaseDirectory;
        var entries = profiles.Select(profile => GtpEngineProfilePolicy.Normalize(profile, listDirectory)).ToArray();
        var content = GtpEngineCatalogDocumentCodec.Serialize(entries, listDirectory);
        _passwords.Save(entries.Select(profile => KeyValuePair.Create(profile.Id, profile.DefaultCgosPlainTextPassword)), () =>
        {
            if (_store.Exists(ListPath))
            {
                var previous = _store.ReadAllText(ListPath);
                using var document = System.Text.Json.JsonDocument.Parse(previous);
                if (document.RootElement.EnumerateObject().Any(property => property.Name.Equals("gtpEngines", StringComparison.OrdinalIgnoreCase)))
                {
                    var backup = ListPath + ".before-neutral-registration.bak";
                    if (!_store.Exists(backup))
                        _store.WriteAllText(backup, CatalogPasswordStore.RemoveLegacyPassword(previous, "defaultCgosPlainTextPassword", out _));
                }
            }
            _store.WriteAllText(ListPath, content);
        });
        SanitizeLegacyBackup();
    }

    private void SanitizeLegacyBackup()
    {
        var backup = ListPath + ".before-neutral-registration.bak";
        if (!_store.Exists(backup)) return;
        var previous = _store.ReadAllText(backup);
        var sanitized = CatalogPasswordStore.RemoveLegacyPassword(previous, "defaultCgosPlainTextPassword", out var removed);
        if (removed) _store.WriteAllText(backup, sanitized);
    }

    private static string CreateUniqueId(IEnumerable<string> usedIds)
    {
        var used = new HashSet<string>(usedIds, StringComparer.Ordinal);
        string id;
        do id = Guid.NewGuid().ToString("N"); while (!used.Add(id));
        return id;
    }
}
