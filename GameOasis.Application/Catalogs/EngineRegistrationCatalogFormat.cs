namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;

/// <summary>Catalog format used when only the common launch and protocol registration data is available.</summary>
public sealed class EngineRegistrationCatalogFormat : IEngineCatalogFormat<EngineRegistration>
{
    public static EngineRegistrationCatalogFormat Instance { get; } = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    // Keep unknown data in the catalog only; ToRegistration never exposes it to the lobby or connectors.
    private sealed class StoredRegistration : EngineRegistration
    {
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? AdditionalSettings { get; set; }
    }

    public EngineRegistration Copy(EngineRegistration profile)
    {
        var copy = new StoredRegistration
        {
            AdditionalSettings = profile is StoredRegistration stored && stored.AdditionalSettings is { } additional
                ? new(additional, StringComparer.Ordinal) : null,
        };
        profile.CopyRegistrationTo(copy);
        return copy;
    }

    public EngineRegistration WithRegistration(EngineRegistration registration, EngineRegistration? existing)
    {
        var profile = existing is not null && existing.Id == registration.Id ? Copy(existing) : new StoredRegistration();
        registration.CopyRegistrationTo(profile);
        return profile;
    }

    public EngineRegistration Normalize(EngineRegistration profile, string directory)
    {
        var copy = Copy(profile);
        EngineRegistrationPolicy.Normalize(copy, directory);
        return copy;
    }

    public EngineCatalogReadResult<EngineRegistration> Read(ICatalogDocumentStore store, string path)
    {
        if (!store.Exists(path)) return new([], false, false);
        var document = ReadDocument(store, path);
        var arrayKey = FindRegistrationArray(document);
        var registrations = document[arrayKey]!.Deserialize<List<StoredRegistration>>(Json)
            ?? throw new InvalidDataException("Missing engine registrations.");
        var directory = Path.GetDirectoryName(path) ?? AppContext.BaseDirectory;
        var profiles = new List<EngineRegistration>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var repaired = false;
        var changed = false;
        foreach (var registration in registrations.Where(item => !string.IsNullOrWhiteSpace(item.ExecutablePath)))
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

    public void Write(ICatalogDocumentStore store, string path, IReadOnlyList<EngineRegistration> profiles)
    {
        var exists = store.Exists(path);
        var document = exists ? ReadDocument(store, path) : new JsonObject();
        var arrayKey = exists ? FindRegistrationArray(document) : "engines";

        // Updating an existing catalog preserves fields owned by other applications.
        // New catalogs receive only the common registrations, avoiding copies of private legacy options.
        document[arrayKey] = exists
            ? JsonSerializer.SerializeToNode(profiles.Select(profile => (StoredRegistration)Copy(profile)).ToArray(), Json)
            : JsonSerializer.SerializeToNode(profiles.Select(profile => profile.ToRegistration()).ToArray(), Json);
        store.WriteAllText(path, document.ToJsonString(Json));
    }

    private static JsonObject ReadDocument(ICatalogDocumentStore store, string path) =>
        JsonNode.Parse(store.ReadAllText(path)) as JsonObject
            ?? throw new InvalidDataException("Invalid engine catalog.");

    private static string FindRegistrationArray(JsonObject document)
    {
        var canonical = document.FirstOrDefault(property =>
            property.Key.Equals("engines", StringComparison.OrdinalIgnoreCase));
        if (canonical.Key is not null && canonical.Value is JsonArray) return canonical.Key;

        // Older catalogs may use an application-specific key for their single registration array.
        var candidates = document.Where(property => property.Value is JsonArray array &&
            array.All(entry => entry is JsonObject profile && profile.Any(field =>
                field.Key.Equals("executablePath", StringComparison.OrdinalIgnoreCase)))).ToArray();
        if (candidates.Length == 1) return candidates[0].Key;
        throw new InvalidDataException("Missing engine registrations.");
    }

    public void Maintain(ICatalogDocumentStore store, string path) { }
}
