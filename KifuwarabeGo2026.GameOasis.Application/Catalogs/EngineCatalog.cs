namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;

public sealed record EngineCatalogReadResult<TProfile>(IReadOnlyList<TProfile> Profiles, bool RequiresSave, bool DuplicateIdsRepaired)
    where TProfile : EngineRegistration;

public interface IEngineCatalogFormat<TProfile> where TProfile : EngineRegistration
{
    TProfile Normalize(TProfile profile, string directory);
    TProfile Copy(TProfile profile);
    TProfile WithRegistration(EngineRegistration registration, TProfile? existing);
    EngineCatalogReadResult<TProfile> Read(ICatalogDocumentStore store, string path);
    void Write(ICatalogDocumentStore store, string path, IReadOnlyList<TProfile> profiles);
    void Maintain(ICatalogDocumentStore store, string path);
}

/// <summary>Identifies a registration copy whose format-specific settings are inherited from an existing engine.</summary>
public sealed record EngineRegistrationCopy(string SourceId, string TargetId);

/// <summary>The lobby only sees the common registration fields, regardless of the persisted format.</summary>
public interface IEngineRegistrationCatalog
{
    string ListPath { get; }
    IReadOnlyList<EngineRegistration> Registrations { get; }
    bool DuplicateIdsRepaired { get; }
    void SaveRegistrations(IEnumerable<EngineRegistration> registrations, EngineRegistrationCopy? copy = null);
    void CopyTo(string targetPath);
}

/// <summary>Persistent engine registration, independent of game-specific participation settings.</summary>
public sealed class EngineCatalog<TProfile> : IEngineRegistrationCatalog where TProfile : EngineRegistration
{
    private readonly ICatalogDocumentStore _store;
    private readonly IEngineCatalogFormat<TProfile> _format;

    private EngineCatalog(ICatalogDocumentStore store, IEngineCatalogFormat<TProfile> format, string path,
        EngineCatalogReadResult<TProfile> result)
    {
        _store = store;
        _format = format;
        ListPath = path;
        Profiles = result.Profiles;
        RequiresSave = result.RequiresSave;
        DuplicateIdsRepaired = result.DuplicateIdsRepaired;
    }

    public string ListPath { get; }
    public IReadOnlyList<TProfile> Profiles { get; private set; }
    public bool RequiresSave { get; }
    public bool DuplicateIdsRepaired { get; }
    public IReadOnlyList<EngineRegistration> Registrations => Profiles.Select(profile => profile.ToRegistration()).ToArray();

    public static EngineCatalog<TProfile> LoadFromDefaultLocation(ICatalogDocumentStore store, string listPath,
        string? developmentListPath, IEnumerable<TProfile> releaseDefaultProfiles, string releaseDefaultDirectory,
        IEngineCatalogFormat<TProfile> format)
    {
        if (!store.Exists(listPath))
        {
            var defaults = releaseDefaultProfiles.Select(profile => format.Normalize(profile, releaseDefaultDirectory)).ToArray();
            new EngineCatalog<TProfile>(store, format, listPath, new(defaults, false, false)).Save(defaults);
        }

        var catalog = Load(store, listPath, format);
        if (catalog.RequiresSave)
        {
            var repaired = catalog.DuplicateIdsRepaired;
            catalog.Save(catalog.Profiles);
            catalog = Load(store, listPath, format);
            if (repaired) catalog = new(store, format, listPath, new(catalog.Profiles, catalog.RequiresSave, true));
        }
        format.Maintain(store, listPath);
        if (developmentListPath is null) return catalog;
        var profiles = catalog.Profiles.ToList();
        var developmentDefault = Load(store, developmentListPath, format).Profiles.FirstOrDefault();
        if (developmentDefault is null || profiles.Any(profile => string.Equals(profile.ExecutablePath,
                developmentDefault.ExecutablePath, StringComparison.OrdinalIgnoreCase))) return catalog;
        var imported = format.Copy(developmentDefault);
        var usedIds = profiles.Select(profile => profile.Id).ToHashSet(StringComparer.Ordinal);
        while (usedIds.Contains(imported.Id)) imported.Id = Guid.NewGuid().ToString("N");
        profiles.Insert(0, imported);
        catalog.Save(profiles);
        var reloaded = Load(store, listPath, format);
        return catalog.DuplicateIdsRepaired
            ? new(store, format, listPath, new(reloaded.Profiles, reloaded.RequiresSave, true)) : reloaded;
    }

    public static EngineCatalog<TProfile> Load(ICatalogDocumentStore store, string listPath, IEngineCatalogFormat<TProfile> format) =>
        new(store, format, listPath, format.Read(store, listPath));

    public void Save(IEnumerable<TProfile> profiles)
    {
        var directory = Path.GetDirectoryName(ListPath) ?? AppContext.BaseDirectory;
        var entries = profiles.Select(profile => _format.Normalize(profile, directory)).ToArray();
        _format.Write(_store, ListPath, entries);
        Profiles = entries;
    }

    public void SaveRegistrations(IEnumerable<EngineRegistration> registrations, EngineRegistrationCopy? copy = null)
    {
        var entries = registrations.Select(registration => registration.ToRegistration()).ToArray();
        var existing = _format.Read(_store, ListPath).Profiles.ToDictionary(profile => profile.Id, StringComparer.Ordinal);
        if (copy is { } requested && (requested.SourceId == requested.TargetId || !entries.Any(entry => entry.Id == requested.TargetId) ||
            (!existing.ContainsKey(requested.SourceId) && !existing.ContainsKey(requested.TargetId))))
            throw new InvalidOperationException("Invalid engine registration copy.");

        var profiles = entries.Select(entry =>
        {
            var previous = existing.GetValueOrDefault(entry.Id);
            if (previous is null && copy is { } requestedCopy && requestedCopy.TargetId == entry.Id)
                previous = existing.GetValueOrDefault(requestedCopy.SourceId);
            return _format.WithRegistration(entry, previous);
        }).ToArray();
        Save(profiles);
    }

    public void CopyTo(string targetPath) => Load(_store, targetPath, _format).Save(_format.Read(_store, ListPath).Profiles);
}
