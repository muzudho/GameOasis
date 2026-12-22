namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using global::GameOasis.Shared.GameRecords;
using KifuwarabeGo2026.GameOasis.Storage;

internal sealed class PlayRoomRecordFolders(string filePath)
{
    private readonly FileCatalogDocumentStore _documents = new();
    private GameRecordStorageSettings _settings = new(2, new(StringComparer.Ordinal));

    public string? PrimaryRoot => _settings.PrimaryRoot;
    public string? GetFolder(string playRoomId) => _settings.Folders.GetValueOrDefault(playRoomId);
    public GameRecordStorage Resolve(string playRoomId, string gameFolder) =>
        GameRecordStorage.Resolve(_settings, playRoomId, gameFolder);

    public void Load()
    {
        _settings = new(2, new(StringComparer.Ordinal));
        var readPath = _documents.Exists(filePath) ? filePath :
            Path.Combine(Path.GetDirectoryName(filePath)!, "play-room-record-folders.local.json");
        if (!_documents.Exists(readPath))
            return;

        var document = JsonSerializer.Deserialize<GameRecordStorageSettings>(_documents.ReadAllText(readPath), GameRecordStorage.Json);
        if (document is not { SchemaVersion: 1 or 2, Folders: not null } ||
            document.PrimaryRoot is { } root && !Path.IsPathFullyQualified(root))
            throw new InvalidDataException("プレイルーム別の棋譜保存場所の設定形式を読み取れません。");

        foreach (var (id, path) in document.Folders)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                throw new InvalidDataException("プレイルーム別の棋譜保存場所の設定に無効なパスがあります。");
        }

        _settings = document with { SchemaVersion = 2 };
    }

    public void SaveFolder(string playRoomId, string? folder)
    {
        var updated = new Dictionary<string, string>(_settings.Folders, StringComparer.Ordinal);
        if (folder is null)
            updated.Remove(playRoomId);
        else
            updated[playRoomId] = Path.GetFullPath(folder);

        Save(_settings with { Folders = updated });
    }

    public void SavePrimaryRoot(string folder) => Save(_settings with { PrimaryRoot = Path.GetFullPath(folder) });

    public void SaveMode(string id, GameRecordStorageMode mode)
    {
        var modes = new Dictionary<string, GameRecordStorageMode>(_settings.Modes ?? new(), StringComparer.Ordinal)
        {
            [id] = mode,
        };
        Save(_settings with { Modes = modes });
    }

    private void Save(GameRecordStorageSettings settings)
    {
        _documents.WriteAllText(filePath, JsonSerializer.Serialize(settings, GameRecordStorage.Json));
        _settings = settings;
    }
}
