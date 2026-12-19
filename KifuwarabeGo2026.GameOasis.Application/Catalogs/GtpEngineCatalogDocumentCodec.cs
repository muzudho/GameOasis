namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;

public sealed record GtpEngineCatalogDocumentResult(IReadOnlyList<GtpEngineProfile> Profiles, bool RequiresSave, bool DuplicateIdsRepaired);

public static class GtpEngineCatalogDocumentCodec
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static GtpEngineCatalogDocumentResult Deserialize(string json, string listDirectory)
    {
        var document = JsonSerializer.Deserialize<Document>(json, JsonOptions) ?? new();
        var profiles = document.Engines is null ? document.GtpEngines ?? [] : document.Engines.Select(registration =>
        {
            var profile = document.GtpParticipationDefaults.TryGetValue(registration.Id, out var defaults)
                ? defaults.Deserialize<GtpEngineProfile>(JsonOptions) ?? new() : new GtpEngineProfile();
            profile.Id = registration.Id; profile.DisplayName = registration.DisplayName;
            profile.ExecutablePath = registration.ExecutablePath; profile.WorkingDirectoryModel = registration.WorkingDirectoryModel;
            profile.Arguments = registration.Arguments;
            profile.VerifiedEngineProtocols = registration.VerifiedEngineProtocols;
            return profile;
        }).ToList();
        var requiresSave = profiles.Any(profile => string.IsNullOrWhiteSpace(profile.Id));
        var duplicateIdsRepaired = false;
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        var normalized = profiles.Where(profile => !string.IsNullOrWhiteSpace(profile.ExecutablePath))
            .Select(profile => GtpEngineProfilePolicy.Normalize(profile, listDirectory))
            .Select(profile =>
            {
                if (usedIds.Add(profile.Id)) return profile;
                profile.Id = CreateUniqueId(usedIds);
                requiresSave = true;
                duplicateIdsRepaired = true;
                return profile;
            }).ToList();
        return new(normalized, requiresSave, duplicateIdsRepaired);
    }

    public static string Serialize(IEnumerable<GtpEngineProfile> profiles, string listDirectory)
    {
        var entries = profiles.Select(profile => ToStoredEntry(GtpEngineProfilePolicy.Normalize(profile, listDirectory), listDirectory)).ToList();
        var defaults = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var profile in entries)
        {
            // Legacy Go defaults survive a round trip, outside the protocol-neutral registrations.
            var node = JsonSerializer.SerializeToNode(profile, JsonOptions)!.AsObject();
            foreach (var key in new[] { "id", "displayName", "executablePath", "workingDirectory", "arguments", "verifiedEngineProtocols", "defaultCgosPlainTextPassword" }) node.Remove(key);
            if (profile.HasParticipationDefaults)
                defaults[profile.Id] = JsonSerializer.SerializeToElement(node, JsonOptions);
        }
        return JsonSerializer.Serialize(new Document { Engines = entries.Select(entry => entry.ToRegistration()).ToList(), GtpParticipationDefaults = defaults }, JsonOptions);
    }

    private static string CreateUniqueId(ISet<string> usedIds)
    {
        string id;
        do id = Guid.NewGuid().ToString("N"); while (!usedIds.Add(id));
        return id;
    }

    private static GtpEngineProfile ToStoredEntry(GtpEngineProfile profile, string listDirectory)
    {
        var entry = profile.Clone();
        entry.ExecutablePath = ToStoredPath(entry.ExecutablePath, listDirectory);
        entry.WorkingDirectoryModel = WorkingDirectoryModel.FromString(ToStoredPath(entry.WorkingDirectoryModel.Value, listDirectory));
        return entry;
    }

    private static string ToStoredPath(string path, string listDirectory)
    {
        if (string.IsNullOrWhiteSpace(path) || !GtpEngineProfilePolicy.HasDirectoryPart(path)) return path;
        try { return Path.GetRelativePath(listDirectory, Path.GetFullPath(path)); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return path; }
    }

    private sealed class Document
    {
        public List<EngineRegistration>? Engines { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<GtpEngineProfile>? GtpEngines { get; set; }
        public Dictionary<string, JsonElement> GtpParticipationDefaults { get; set; } = new(StringComparer.Ordinal);
    }
}
