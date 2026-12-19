namespace KifuwarabeGo2026.GameOasis.Storage;

using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using global::GameOasis.Shared.GameRecords;

/// <summary>Reads package metadata without executing the selected program.</summary>
public static class ConnectorManifestFile
{
    public static ConnectorRegistration LoadForExecutable(string executablePath)
    {
        var executable = Path.GetFullPath(executablePath);
        if (!File.Exists(executable) || !Path.GetExtension(executable).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Select an existing connector .exe.");
        var manifest = Path.Combine(Path.GetDirectoryName(executable)!, "connector.json");
        if (!File.Exists(manifest)) throw new FileNotFoundException("connector.json must be next to the selected .exe.", manifest);
        if (new FileInfo(manifest).Length > 65536) throw new InvalidDataException("connector.json is too large.");
        Manifest? data;
        try { data = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifest), new JsonSerializerOptions(JsonSerializerDefaults.Web)); }
        catch (JsonException error) { throw new InvalidDataException("Invalid connector.json. Register the package again after correcting it.", error); }
        if (data is null || data.SchemaVersion != 1 || string.IsNullOrWhiteSpace(data.Id) || data.Id.Length > 160 || data.Id is "." or ".." ||
            !Regex.IsMatch(data.Id, @"\A[A-Za-z0-9._-]+\z") || string.IsNullOrWhiteSpace(data.DisplayName) ||
            data.DisplayName.Length > 160 || data.DisplayName.IndexOfAny(['\r', '\n']) >= 0 ||
            !System.Version.TryParse(data.Version, out _) || !Regex.IsMatch(data.Protocol ?? "", @"\A[A-Za-z][A-Za-z0-9._-]{0,63}\z") ||
                !Regex.IsMatch(data.Transport ?? "", @"\Agame-oasis\." + Regex.Escape((data.Protocol ?? "").ToLowerInvariant()) + @"-stdio\.v[1-9][0-9]*\z"))
            throw new InvalidDataException("Unsupported or invalid connector manifest (schema, identity, version, or transport).");
        if (string.IsNullOrWhiteSpace(data.Executable) || data.Executable.Contains('\\') || data.Executable.Contains('/') ||
            data.Executable.Contains(':') || !string.Equals(data.Executable, Path.GetFileName(executable), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The manifest executable must match the selected .exe in the same folder.");
        if (data.UpdateSource is not null && !ConnectorUpdateSources.IsValid(data.UpdateSource))
            throw new InvalidDataException("Invalid GitHub update source in connector.json.");
        if (data.LogFolder is not null && !ConnectorRegistrationCatalog.IsValidLogFolder(data.LogFolder))
            throw new InvalidDataException("logFolder must be a single folder name relative to the application log root.");
        return new(data.Id, data.DisplayName, data.Protocol!)
        {
            Version = data.Version, Transport = data.Transport!, ExecutablePath = executable,
            ManifestPath = manifest, UpdateSource = data.UpdateSource, GameRecordFolders = data.GameRecordFolders,
            GameRecordFolderKey = data.GameRecordFolderKey,
            LogFolder = data.LogFolder,
        };
    }
    private sealed record Manifest(int SchemaVersion, string Id, string DisplayName, string Version,
        string Executable, string Protocol, string Transport, ConnectorUpdateSource? UpdateSource,
        GameRecordFolderSource? GameRecordFolders, string? GameRecordFolderKey, string? LogFolder);
}
