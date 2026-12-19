namespace KifuwarabeGo2026.LobbyGui.Application;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using System.Collections.Generic;

/// <summary>ロビー画面へ投影する、盤面や棋譜を含まない開始前状態です。</summary>
public sealed record LobbyViewState(
    IReadOnlyList<GtpEngineProfile> GtpEngines,
    IReadOnlyList<EntryProfile> Entries,
    IReadOnlyList<ClientIdentityProfile> ClientIdentities,
    string ApplicationSettingsPath,
    string GtpEngineSettingsPath,
    bool DuplicateGtpEngineIdsRepaired,
    string? CommunicationWarning = null);
