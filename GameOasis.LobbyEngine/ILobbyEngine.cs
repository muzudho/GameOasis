namespace KifuwarabeGo2026.LobbyEngine;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;

/// <summary>ロビーGUIがカタログの読込と保存を依頼する同一プロセス境界です。</summary>
public interface ILobbyEngine
{
    LobbyState LoadState();
    void SaveEngines(IEnumerable<EngineRegistration> profiles, EngineRegistrationCopy? copy = null);
    void SaveEntries(IEnumerable<EntryProfile> profiles);
    void SaveClientIdentities(IEnumerable<ClientIdentityProfile> profiles);
    void SaveEntriesAndClientIdentities(
        IEnumerable<EntryProfile> entries,
        IEnumerable<ClientIdentityProfile> clientIdentities);
}
