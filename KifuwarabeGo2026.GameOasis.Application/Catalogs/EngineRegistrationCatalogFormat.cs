namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;

/// <summary>Default catalog format for applications that only need launch and protocol registration data.</summary>
public sealed class EngineRegistrationCatalogFormat : IEngineCatalogFormat<EngineRegistration>
{
    public static EngineRegistrationCatalogFormat Instance { get; } = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private sealed record Document(IReadOnlyList<EngineRegistration> Engines);

    public EngineRegistration Copy(EngineRegistration profile) => profile.ToRegistration();
    public EngineRegistration WithRegistration(EngineRegistration registration, EngineRegistration? existing) => registration.ToRegistration();

    public EngineRegistration Normalize(EngineRegistration profile, string directory)
    {
        var copy = Copy(profile);
        EngineRegistrationPolicy.Normalize(copy, directory);
        return copy;
    }

    public EngineCatalogReadResult<EngineRegistration> Read(ICatalogDocumentStore store, string path)
    {
        if (!store.Exists(path)) return new([], false, false);
        var document = JsonSerializer.Deserialize<Document>(store.ReadAllText(path), Json)
            ?? throw new InvalidDataException("Invalid engine catalog.");
        if (document.Engines is null) throw new InvalidDataException("Missing engine registrations.");
        var directory = Path.GetDirectoryName(path) ?? AppContext.BaseDirectory;
        var profiles = new List<EngineRegistration>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var repaired = false;
        var changed = false;
        foreach (var registration in document.Engines.Where(item => !string.IsNullOrWhiteSpace(item.ExecutablePath)))
        {
            changed |= string.IsNullOrWhiteSpace(registration.Id);
            var profile = Normalize(registration, directory);
            if (!ids.Add(profile.Id))
            {
                do profile.Id = Guid.NewGuid().ToString("N"); while (!ids.Add(profile.Id));
                repaired = changed = true;
            }
            profiles.Add(profile);
        }
        return new(profiles, changed, repaired);
    }

    public void Write(ICatalogDocumentStore store, string path, IReadOnlyList<EngineRegistration> profiles) =>
        store.WriteAllText(path, JsonSerializer.Serialize(new Document(profiles.Select(Copy).ToArray()), Json));

    public void Maintain(ICatalogDocumentStore store, string path) { }
}
