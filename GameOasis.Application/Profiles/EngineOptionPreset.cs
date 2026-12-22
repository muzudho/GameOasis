namespace KifuwarabeGo2026.GameOasis.Application.Profiles;

using System.Text.Json;
using System.Text.Json.Serialization;

public sealed record EngineOptionPreset(string Number, string Name, IReadOnlyDictionary<string, string> Options)
{
    [JsonIgnore]
    public string DisplayLabel => $"{Number} {Name}";

    public EngineOptionPreset Copy() => this with { Options = new Dictionary<string, string>(Options, StringComparer.Ordinal) };

    public static EngineOptionPreset Read(string path)
    {
        var number = Path.GetFileNameWithoutExtension(path);
        if (number.Length == 0 || !number.All(char.IsAsciiDigit) ||
            !Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a numbered JSON file, for example 001.json.");

        using var stream = File.OpenRead(path);
        using var json = JsonDocument.Parse(stream);
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("schemaVersion", out var version) || version.ValueKind != JsonValueKind.Number ||
            !version.TryGetInt32(out var schemaVersion) || schemaVersion != 1 ||
            !root.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(name.GetString()) ||
            !root.TryGetProperty("options", out var options) || options.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Expected schemaVersion 1, a name, and an options object.");

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var option in options.EnumerateObject())
        {
            if (string.IsNullOrWhiteSpace(option.Name) || option.Value.ValueKind != JsonValueKind.String ||
                !values.TryAdd(option.Name, option.Value.GetString()!))
                throw new InvalidDataException("Option IDs must be unique and option values must be strings.");
        }
        return new(number, name.GetString()!.Trim(), values);
    }

    internal static bool AreEqual(EngineOptionPreset? left, EngineOptionPreset? right) =>
        left is null ? right is null : right is not null && left.Number == right.Number && left.Name == right.Name &&
        left.Options.Count == right.Options.Count && left.Options.All(pair =>
            right.Options.TryGetValue(pair.Key, out var value) && value == pair.Value);
}
