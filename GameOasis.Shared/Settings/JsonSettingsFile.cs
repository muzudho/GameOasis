namespace GameOasis.Shared.Settings;

using System.Text.Json;

/// <summary>Stores app-owned settings as an atomic JSON document with optional first-use migration.</summary>
public sealed class JsonSettingsFile<T>(string path, Func<T> createInitial) where T : class
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public string PathName { get; } = Path.GetFullPath(path);
    private bool _hasLoaded;
    private string? _loadedJson;

    public T Load()
    {
        if (!File.Exists(PathName))
        {
            var initial = createInitial();
            try { Write(JsonSerializer.Serialize(initial, Json), overwrite: false); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (!File.Exists(PathName))
                {
                    _hasLoaded = true;
                    _loadedJson = null;
                    return initial;
                }
                throw;
            }
        }
        var contents = File.ReadAllText(PathName);
        var result = JsonSerializer.Deserialize<T>(contents, Json)
            ?? throw new InvalidDataException($"Empty settings document: {PathName}");
        _loadedJson = contents;
        _hasLoaded = true;
        return result;
    }

    public void Save(T settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        using var writeLock = new FileStream(PathName + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, 1, FileOptions.DeleteOnClose);
        if (_hasLoaded && !string.Equals(_loadedJson, File.Exists(PathName) ? File.ReadAllText(PathName) : null, StringComparison.Ordinal))
            throw new IOException("設定が別の操作で更新されました。読み込み直してください。");

        var contents = JsonSerializer.Serialize(settings, Json);
        Write(contents, overwrite: true);
        _loadedJson = contents;
        _hasLoaded = true;
    }

    /// <summary>Reads an old document or one of its properties without modifying the source file.</summary>
    public static T? ReadLegacy(string path, string? propertyName = null)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (propertyName is null) return document.RootElement.Deserialize<T>(Json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                    return property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.Deserialize<T>(Json);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
        return null;
    }

    private void Write(string contents, bool overwrite)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        var temporary = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, contents);
            try { File.Move(temporary, PathName, overwrite); }
            catch (IOException) when (!overwrite && File.Exists(PathName)) { }
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
