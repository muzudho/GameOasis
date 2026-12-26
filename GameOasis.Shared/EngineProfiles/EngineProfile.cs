namespace GameOasis.Shared.EngineProfiles;

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Engine-owned discovery instructions, read before starting a process.</summary>
public sealed record EngineProfile(int SchemaVersion, EngineOptionSource EngineOptions)
{
    public const string FileName = "engine.oasis.json";
    public const int MaximumProfileBytes = 65536;
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
      PropertyNameCaseInsensitive = false, NumberHandling = JsonNumberHandling.Strict };

    public static EngineProfile? ReadForExecutable(string executable)
    {
        var path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable))!, FileName);
        if (!File.Exists(path)) return null; // Existing engines remain usable.
        try
        {
            var text = ReadText(path, MaximumProfileBytes);
            var profile = JsonSerializer.Deserialize<EngineProfile>(text, Json)
                ?? throw new InvalidDataException("Empty " + FileName);
            profile.Validate();
            using var document = JsonDocument.Parse(text);
            var source = profile.EngineOptions;
            string[] allowed = source.Source == "file" ? ["source", "format", "path", "timeoutMilliseconds"]
                : source.Format == "gtp" ? ["source", "format", "command", "definitionFormat", "timeoutMilliseconds"]
                : ["source", "format", "command", "timeoutMilliseconds"];
            if (document.RootElement.GetProperty("engineOptions").EnumerateObject().Any(p => !allowed.Contains(p.Name)))
                throw new InvalidDataException("Unexpected field for this definition source.");
            return profile;
        }
        catch (Exception error) when (error is JsonException or FormatException or ArgumentException)
        { throw new InvalidDataException("Invalid " + FileName + ": " + error.Message, error); }
    }

    public void Validate()
    {
        if (SchemaVersion != 1 || EngineOptions is null)
            throw new InvalidDataException("engine.oasis.json requires schemaVersion 1 and engineOptions.");
        var source = EngineOptions;
        if (source.TimeoutMilliseconds is < 100 or > 120000)
            throw new InvalidDataException("timeoutMilliseconds must be between 100 and 120000.");
        if (source.Source == "file")
        {
            if (source.Format != "universal-forms" || string.IsNullOrWhiteSpace(source.Path) || source.Command is not null || source.DefinitionFormat is not null)
                throw new InvalidDataException("File source requires format universal-forms and path, without process fields.");
            _ = ResolveDefinitionPath(Path.GetFullPath(FileName), source.Path);
        }
        else if (source.Source == "stdio")
        {
            if (source.Path is not null || source.Format is not ("usi" or "uci" or "gtp"))
                throw new InvalidDataException("Stdio source requires format usi, uci or gtp, without path.");
            if (string.IsNullOrWhiteSpace(source.Command) || source.Command.Length > 1024 || source.Command.Any(char.IsControl))
                throw new InvalidDataException("command must be one nonempty standard-input line.");
            if (source.Format == "gtp" ? source.DefinitionFormat is not ("gtp-options" or "universal-forms") : source.DefinitionFormat is not null)
                throw new InvalidDataException("GTP requires definitionFormat gtp-options or universal-forms; USI/UCI do not use it.");
        }
        else throw new InvalidDataException("Unknown engineOptions.source. Use file or stdio.");
    }

    public static string ResolveDefinitionPath(string profilePath, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath) ||
            relativePath.Split('/', '\\').Any(p => p == "..") || relativePath.Contains(':'))
            throw new InvalidDataException("Definition path must stay relative to the engine directory.");
        var directory = Path.GetDirectoryName(Path.GetFullPath(profilePath))!;
        var full = Path.GetFullPath(relativePath, directory);
        if (!full.StartsWith(directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidDataException("Definition path escapes the engine directory.");
        return full;
    }

    internal static string ReadText(string path, int maximumBytes)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (input.Length > maximumBytes) throw new InvalidDataException("Definition file is too large.");
        var bytes = new byte[input.Length]; input.ReadExactly(bytes);
        var offset = bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) ? 3 : 0;
        return new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset);
    }
}

public sealed record EngineOptionSource(string Source, string Format, string? Path = null,
    string? Command = null, string? DefinitionFormat = null, int TimeoutMilliseconds = 10000);
