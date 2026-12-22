namespace KifuwarabeGo2026.LobbyGui.Application;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using System.Collections.Generic;

/// <summary>ロビーGUIの操作を永続化へ接続するコマンド境界です。</summary>
public interface ILobbyGuiCommands
{
    LobbyViewState LoadViewState();
    void SaveEngines(IEnumerable<EngineRegistration> profiles, EngineRegistrationCopy? copy = null);
    void SaveEntries(IEnumerable<EntryProfile> profiles);
    void SaveClientIdentities(IEnumerable<ClientIdentityProfile> profiles);
    void SaveEntriesAndClientIdentities(IEnumerable<EntryProfile> entries, IEnumerable<ClientIdentityProfile> clientIdentities);
}
