namespace KifuwarabeGo2026.GameOasis.Application.Storage;

using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>カタログの ID に対応するパスワードを非公開のローカルファイルへ保存します。</summary>
internal sealed class CatalogPasswordStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly ICatalogDocumentStore _store;
    private readonly string _path;
    private Dictionary<string, string> _passwords;

    private CatalogPasswordStore(ICatalogDocumentStore store, string path, Dictionary<string, string> passwords)
    {
        _store = store;
        _path = path;
        _passwords = passwords;
    }

    public static CatalogPasswordStore Load(ICatalogDocumentStore store, string catalogPath)
    {
        var path = Path.Combine(Path.GetDirectoryName(catalogPath) ?? AppContext.BaseDirectory,
            "." + Path.GetFileNameWithoutExtension(catalogPath) + ".secrets.local.json");
        var passwords = store.Exists(path)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(store.ReadAllText(path))
                ?? throw new InvalidDataException("パスワードファイルを読み込めませんでした。")
            : new Dictionary<string, string>(StringComparer.Ordinal);
        if (passwords.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null))
            throw new InvalidDataException("パスワードファイルの形式が不正です。");
        return new(store, path, passwords);
    }

    public string Resolve(string id, string legacyPassword) =>
        _passwords.TryGetValue(id, out var password) ? password : legacyPassword;

    public void Save(IEnumerable<KeyValuePair<string, string>> passwords, Action saveMetadata)
    {
        var updated = passwords.Where(pair => !string.IsNullOrEmpty(pair.Value))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        // Store incoming passwords before removing them from a legacy catalog.
        // Only discard credentials for deleted profiles after the metadata save succeeds.
        var merged = new Dictionary<string, string>(_passwords, StringComparer.Ordinal);
        foreach (var pair in updated) merged[pair.Key] = pair.Value;
        Write(merged);
        saveMetadata();
        Write(updated);
    }

    private void Write(Dictionary<string, string> updated)
    {
        if (_passwords.Count == updated.Count && updated.All(pair =>
                _passwords.TryGetValue(pair.Key, out var previous) && previous == pair.Value)) return;

        _store.WritePrivateText(_path, JsonSerializer.Serialize(updated, JsonOptions));
        _passwords = updated;
    }

    public static string RemoveLegacyPassword(string json, string propertyName, out bool removed)
    {
        var node = JsonNode.Parse(json);
        removed = RemoveProperty(node, propertyName);
        return removed ? node!.ToJsonString(JsonOptions) : json;
    }

    private static bool RemoveProperty(JsonNode? node, string propertyName)
    {
        var removed = false;
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(pair => pair.Key).ToArray())
            {
                if (string.Equals(key, propertyName, StringComparison.OrdinalIgnoreCase))
                    removed |= obj.Remove(key);
                else
                    removed |= RemoveProperty(obj[key], propertyName);
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array) removed |= RemoveProperty(item, propertyName);
        }
        return removed;
    }
}
