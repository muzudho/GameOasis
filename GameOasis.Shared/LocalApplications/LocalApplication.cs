namespace GameOasis.Shared.LocalApplications;
using System.Diagnostics;
using System.Text.Json;
using GameOasis.Shared.GameRecords;

public sealed record LocalApplicationEngine(string Id,string Name,string Executable,string Arguments,string? WorkingDirectory,IReadOnlyList<string> ConfirmedProtocols)
{
    public string? LaunchFingerprint { get; init; }
}
public sealed record LocalApplicationEntry(string Id,string Name,string EngineId,IReadOnlyDictionary<string,string> Options)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? OptionsPreset { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyLeagueEntryId { get; init; }
}
public sealed record LocalApplicationHumanEntry(string Id, string Name);
/// <summary>Launch-only projection. No remote identities or credentials are part of this contract.</summary>
public sealed record LocalApplicationRequest(int SchemaVersion,string RequestId,IReadOnlyList<LocalApplicationEngine> Engines,IReadOnlyList<LocalApplicationEntry> Entries)
{
    public IReadOnlyList<LocalApplicationHumanEntry> HumanEntries { get; init; } = [];
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){WriteIndented=true};
    public static LocalApplicationRequest Read(string path)
    {
        var value=JsonSerializer.Deserialize<LocalApplicationRequest>(File.ReadAllText(path),Json) ?? throw new FormatException("Empty application request.");
        if(value.SchemaVersion!=1 || string.IsNullOrWhiteSpace(value.RequestId) || value.Engines is null || value.Entries is null)throw new FormatException("Invalid application request.");
        if(value.Engines.Any(e=>e is null || string.IsNullOrWhiteSpace(e.Id) || e.ConfirmedProtocols is null) || value.Engines.Select(e=>e.Id).Distinct().Count()!=value.Engines.Count || value.Entries.Any(e=>e is null || e.Options is null || string.IsNullOrWhiteSpace(e.Id)) || value.Entries.Select(e=>e.Id).Distinct().Count()!=value.Entries.Count)throw new FormatException("Invalid application registrations.");
        if (value.HumanEntries is null || value.HumanEntries.Any(entry => entry is null ||
            string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Name)) ||
            value.HumanEntries.Select(entry => entry.Id).Distinct(StringComparer.Ordinal).Count() != value.HumanEntries.Count)
            throw new FormatException("Invalid human entry registrations.");
        return value;
    }
}

/// <summary>One independently configurable record-saving use advertised by a local application.</summary>
public sealed record LocalApplicationRecordService(string Id, string Title)
{
    public string? GameRecordFolderKey { get; init; }
    public GameRecordFolderSource? GameRecordFolders { get; init; }
    public string? GameRecordDirectory { get; init; }

    public string StorageId(string applicationId) => Id == "default"
        ? "local-app:" + applicationId
        : $"local-app-record-folder:{Uri.EscapeDataString(applicationId)}:{Id}";

    internal bool IsValid => !string.IsNullOrWhiteSpace(Id) && Id.Length <= 80 &&
        Id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') &&
        !string.IsNullOrWhiteSpace(Title) && Title.Length <= 120 && !Title.Any(char.IsControl) &&
        (GameRecordFolderKey is null || GameRecordFolderKey.Length > 0 && GameRecordFolderKey.All(char.IsAsciiLetterOrDigit));
}

/// <summary>Opt-in host for a Game Oasis Play Room launch request.</summary>
public sealed record LocalApplicationPlayRoomHost(string GameId, string RoomTypeId, string? Executable = null);

public sealed record LocalApplicationManifest(int SchemaVersion,string Id,string Title,string Caption,string Executable)
{
    // Omitted for apps that do not advertise records. An empty value declares saving without a fixed folder.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? GameRecordDirectory { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GameRecordFolderSource? GameRecordFolders { get; init; }
    public string? GameRecordFolderKey { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<LocalApplicationRecordService>? GameRecordServices { get; init; }
    public string? LocalLeagueGame { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public LocalLeagueGameDefinition? LocalLeague { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LobbyBadge { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<LocalApplicationPlayRoomHost>? PlayRoomHosts { get; init; }

    /// <summary>A card label supplied by the application, with its declared game as a legacy fallback.</summary>
    public string? GetLobbyBadge() => !string.IsNullOrWhiteSpace(LobbyBadge) ? LobbyBadge.Trim() :
        LocalLeague is { } league ? league.ProtocolLabel ?? league.EngineProtocol.ToUpperInvariant() :
        !string.IsNullOrWhiteSpace(LocalLeagueGame) ? LocalLeagueGame.Trim().ToUpperInvariant() : null;

    public static LocalApplicationManifest Read(string path)
    {
        var manifest=JsonSerializer.Deserialize<LocalApplicationManifest>(File.ReadAllText(path),LocalApplicationRequest.Json) ?? throw new FormatException("Empty local application manifest.");
        if(manifest.SchemaVersion!=1 || string.IsNullOrWhiteSpace(manifest.Id) || manifest.Id.Length>200 || string.IsNullOrWhiteSpace(manifest.Title) || manifest.Caption is null || string.IsNullOrWhiteSpace(manifest.Executable))throw new FormatException("Invalid local application manifest.");
        if (manifest.LobbyBadge is { } badge && (badge.Length > 48 || badge.Any(char.IsControl)))
            throw new FormatException("Invalid local application lobby badge.");
        if (manifest.LocalLeague is { } league && (!league.IsValid ||
            manifest.LocalLeagueGame is { } legacyKey && legacyKey != league.GameKey))
            throw new FormatException("Invalid local application league definition.");
        if (manifest.GameRecordServices is { } services &&
            (services.Any(service => service is null || !service.IsValid) ||
             services.Select(service => service.Id).Distinct(StringComparer.Ordinal).Count() != services.Count))
            throw new FormatException("Invalid or duplicate local application record services.");
        _=manifest.ExecutablePath(path);
        if (manifest.PlayRoomHosts is { } hosts)
        {
            if (hosts.Any(host => host is null || string.IsNullOrWhiteSpace(host.GameId) ||
                string.IsNullOrWhiteSpace(host.RoomTypeId) || host.GameId.Any(char.IsControl) || host.RoomTypeId.Any(char.IsControl)) ||
                hosts.Select(host => (host.GameId, host.RoomTypeId)).Distinct().Count() != hosts.Count)
                throw new FormatException("Invalid or duplicate local application play-room hosts.");
            foreach (var host in hosts) _ = manifest.PlayRoomExecutablePath(path, host);
        }
        return manifest;
    }
    public string ExecutablePath(string manifestPath)
        => ResolveExecutablePath(manifestPath, Executable);

    public string PlayRoomExecutablePath(string manifestPath, LocalApplicationPlayRoomHost host)
        => ResolveExecutablePath(manifestPath, host.Executable ?? Executable);

    private static string ResolveExecutablePath(string manifestPath, string executable)
    {
        var root=Path.GetDirectoryName(Path.GetFullPath(manifestPath))!;
        var path=Path.GetFullPath(executable,root);
        if(Path.IsPathRooted(executable) || !path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || Path.GetExtension(path).ToLowerInvariant() is not (".exe" or ".dll") || !File.Exists(path))throw new FormatException("Application executable must exist inside its package.");
        return path;
    }
    public ProcessStartInfo StartInfo(string manifestPath,string requestPath)
    {
        var executable=ExecutablePath(manifestPath);var start=new ProcessStartInfo{FileName=executable,WorkingDirectory=Path.GetDirectoryName(executable),UseShellExecute=false};
        if(Path.GetExtension(executable).Equals(".dll",StringComparison.OrdinalIgnoreCase)){start.FileName="dotnet";start.ArgumentList.Add(executable);}
        start.ArgumentList.Add("--game-oasis-launch");start.ArgumentList.Add(Path.GetFullPath(requestPath));return start;
    }
}
public sealed record LocalApplicationRegistration(string Id,string Title,string Caption,string ManifestPath);
public sealed class LocalApplicationCatalog(string path)
{
    public string StoragePath {get;}=Path.GetFullPath(path);
    public IReadOnlyList<LocalApplicationRegistration> Load()
    {
        if(!File.Exists(StoragePath))return [];
        var rows=JsonSerializer.Deserialize<LocalApplicationRegistration[]>(File.ReadAllText(StoragePath),LocalApplicationRequest.Json) ?? throw new FormatException("Empty application catalog.");
        if(rows.Any(r=>r is null || string.IsNullOrWhiteSpace(r.Id) || string.IsNullOrWhiteSpace(r.ManifestPath)) || rows.Select(r=>r.Id).Distinct().Count()!=rows.Length)throw new FormatException("Invalid application catalog.");
        return rows;
    }
    public LocalApplicationRegistration Register(string manifestPath)
    {
        manifestPath=Path.GetFullPath(manifestPath);var manifest=LocalApplicationManifest.Read(manifestPath);
        var entry=new LocalApplicationRegistration(manifest.Id,manifest.Title,manifest.Caption,manifestPath);
        var rows=Load().ToList();var i=rows.FindIndex(r=>r.Id==entry.Id);if(i<0)rows.Add(entry);else rows[i]=entry;Save(rows);return entry;
    }
    public void Remove(string id)=>Save(Load().Where(r=>r.Id!=id).ToArray());
    private void Save(IReadOnlyList<LocalApplicationRegistration> rows)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StoragePath)!);var temp=StoragePath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,JsonSerializer.Serialize(rows,LocalApplicationRequest.Json));File.Move(temp,StoragePath,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
