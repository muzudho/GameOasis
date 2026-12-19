namespace KifuwarabeGo2026.LobbyEngine;

using KifuwarabeGo2026.GameOasis.Application.Profiles;

/// <summary>ロビーの起動時に読み込む、描画技術に依存しないカタログ状態です。</summary>
public sealed record LobbyState(
    IReadOnlyList<EngineRegistration> Engines,
    IReadOnlyList<EntryProfile> Entries,
    IReadOnlyList<ClientIdentityProfile> ClientIdentities,
    string EngineListPath,
    string EntryListPath,
    string ClientIdentityListPath,
    bool DuplicateEngineIdsRepaired);
