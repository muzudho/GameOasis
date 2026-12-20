namespace GameOasis.Shared.GameRecords;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Public, portable engine settings captured during a particular match.</summary>
public static class RecordEngineOptions
{
    private static readonly Regex Identifier = new(@"^[A-Za-z][A-Za-z0-9_-]{0,63}$", RegexOptions.CultureInvariant);
    private static readonly Regex Number = new(@"^-?[0-9]{1,8}(?:\.[0-9]{1,6})?$", RegexOptions.CultureInvariant);
    private static readonly string[] PrivateNameParts = ["password", "passphrase", "passcode", "credential", "token", "secret",
        "auth", "apikey", "api-key", "api_key", "accesskey", "privatekey", "licensekey", "account", "username", "userid", "user-id", "user_id",
        "directory", "endpoint", "network", "proxy", "address"];
    private static readonly string[] PrivateWords = ["path", "file", "dir", "host", "server", "url", "port", "pin", "key", "user", "login", "ip"];

    public static string? PublicValue(string name, string? value)
    {
        if (!Identifier.IsMatch(name) || PrivateNameParts.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase)) ||
            Regex.Split(name, @"[_-]|(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])").Any(word => PrivateWords.Contains(word, StringComparer.OrdinalIgnoreCase)) ||
            new[] { "path", "dir", "file", "host", "url" }.Any(suffix => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))) return null;
        if (value is null) return null;
        value = value.Trim();
        if (bool.TryParse(value, out var boolean)) return boolean ? "true" : "false";
        return Number.IsMatch(value) ? value : null;
    }

    public static SortedDictionary<string, string> Capture(IEnumerable<KeyValuePair<string, string>>? values)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (values is not null)
            foreach (var (name, value) in values)
                if (PublicValue(name, value) is { } safe) result[name] = safe;
        return result;
    }

    public static SortedDictionary<string, string> Capture(JsonElement? values)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (values is { ValueKind: JsonValueKind.Object } document)
            foreach (var property in document.EnumerateObject())
                if (PublicValue(property.Name, property.Value.ToString()) is { } safe) result[property.Name] = safe;
        return result;
    }

    /// <summary>Take the advertised start value of a USI/UCI numeric or boolean option.</summary>
    public static void ReadAdvertisedOption(string line, IDictionary<string, string> values)
    {
        var match = Regex.Match(line, @"^option name (\S+) type (check|spin) default (\S+)(?:\s|$)", RegexOptions.CultureInvariant);
        if (!match.Success) return;
        var name = match.Groups[1].Value;
        if (PublicValue(name, match.Groups[3].Value) is { } value) values[name] = value;
    }

    public static SortedDictionary<string, string> AfterReady(IDictionary<string, string> advertised,
        IEnumerable<KeyValuePair<string, string>>? requested)
    {
        var result = Capture(advertised);
        if (requested is not null)
            foreach (var (name, value) in requested)
                if (advertised.ContainsKey(name))
                {
                    if (PublicValue(name, value) is { } safe) result[name] = safe;
                    else result.Remove(name);
                }
        return result;
    }

    public static string Pairs(IEnumerable<KeyValuePair<string, string>>? values) =>
        string.Join("; ", Capture(values).Select(option => $"{option.Key}={option.Value}"));

    /// <summary>Write a content-addressed definition for a larger combination. The portable inline values remain usable.</summary>
    public static string? Definition(string recordDirectory, IEnumerable<KeyValuePair<string, string>>? values, string? sharedDirectory = null)
    {
        var options = Capture(values);
        if (options.Count < 12 && Pairs(options).Length < 512) return null;
        var payload = JsonSerializer.SerializeToUtf8Bytes(new { schemaVersion = 1, options });
        var id = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        try
        {
            var directory = Path.Combine(sharedDirectory ?? recordDirectory, "engine-options");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, id + ".json");
            if (!File.Exists(path))
            {
                var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllBytes(temporary, payload);
                    try { File.Move(temporary, path); }
                    catch (IOException) when (File.Exists(path)) { }
                }
                finally { File.Delete(temporary); }
            }
            if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(payload)) return null;
            return Path.GetRelativePath(recordDirectory, path).Replace('\\', '/');
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    public static string Comment(string side, IEnumerable<KeyValuePair<string, string>>? values, string? recordDirectory = null, string? sharedDirectory = null)
    {
        var pairs = Pairs(values);
        if (pairs.Length == 0) return "";
        var line = $"EngineOptions v1 {side}: {pairs}";
        if (recordDirectory is not null && Definition(recordDirectory, values, sharedDirectory) is { } reference)
            line += $"\nEngineOptionsRef v1 {side}: {reference}";
        return line;
    }

    public static string AppendComment(params string?[] comments) =>
        string.Join('\n', comments.Where(comment => !string.IsNullOrEmpty(comment)));

    public static string WithDefinitions(string comment, string recordDirectory)
    {
        var lines = comment.Split('\n').ToList();
        foreach (var line in lines.ToArray())
        {
            var match = Regex.Match(line.Trim(), @"^EngineOptions v1 (black|white|sente|gote): (.+)$", RegexOptions.CultureInvariant);
            if (!match.Success) continue;
            var prefix = $"EngineOptionsRef v1 {match.Groups[1].Value}: ";
            lines.RemoveAll(existing => existing.StartsWith(prefix, StringComparison.Ordinal));
            var values = match.Groups[2].Value.Split(';').Select(pair => pair.Trim().Split('=', 2))
                .Where(pair => pair.Length == 2).Select(pair => new KeyValuePair<string, string>(pair[0], pair[1]));
            if (Definition(recordDirectory, values) is { } reference)
                lines.Add(prefix + reference);
        }
        return string.Join('\n', lines);
    }
}
