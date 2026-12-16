namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using KifuwarabeGo2026.Reference.PlayDomain.Go;
using System;
using System.Collections.Generic;

public sealed partial class GoAppSession
{
    // Runtime choices belong to this lobby slot, not to the executable registration.
    private readonly Dictionary<(bool Cgos, GoStone Stone, string EngineId), GtpEngineProfile> _lobbyEngineSettings = new();
    private (bool Cgos, GoStone Stone, string EngineId) _lobbyEngineSettingsKey;
    public bool IsLobbyEngineSettings { get; private set; }

    public void OpenLobbyEngineSettings()
    {
        if (!CanOpenLobbyEngineSettings || IsGtpEngineSelectionForAppProvider) return;
        var index = GtpEngineDialogSelectionIndex;
        var stone = GtpEngineSelectionTargetStone;
        var cgos = IsGtpEngineSelectionForCgos;
        OpenGtpEngineEditPanel();
        IsLobbyEngineSettings = true;
        _lobbyEngineSettingsKey = (cgos, stone, _gtpEngineProfiles[index].Id);
        var entry = cgos ? GetCgosSeedEntry(stone) : GetSelectedEntryProfile(stone);
        GtpEngineEditDraft = ApplyLobbyEngineSettings(CloneEngineWithEntryOptions(_gtpEngineProfiles[index], entry, remote: cgos), stone, cgos);
    }

    public void SaveLobbyEngineSettings(GtpEngineProfile draft)
    {
        if (!IsLobbyEngineSettings) throw new InvalidOperationException("No participation settings are open.");
        _lobbyEngineSettings[_lobbyEngineSettingsKey] = draft.Clone();
        IsGtpEngineEditDirty = false;
        GtpEngineEditSaveMessage = "SAVED FOR THIS LOBBY SLOT";
    }

    private void SetLobbySeed(GoStone stone, bool cgos, GtpEngineProfile engine, string value)
    {
        var clone = engine.Clone();
        clone.GuiOptions[GtpEngineGuiOptions.RandomSeedId] = value;
        _lobbyEngineSettings[(cgos, stone, engine.Id)] = clone;
    }

    private GtpEngineProfile ApplyLobbyEngineSettings(GtpEngineProfile registration, GoStone stone, bool cgos)
    {
        var clone = registration.Clone();
        if (_lobbyEngineSettings.TryGetValue((cgos, stone, registration.Id), out var settings))
        {
            clone.EnableGtpLog = settings.EnableGtpLog;
            clone.InitialPositionProfileId = settings.InitialPositionProfileId;
            clone.InitialPositionManualPreferredMethod = settings.InitialPositionManualPreferredMethod;
            clone.GuiOptions = new(settings.GuiOptions);
            clone.DiscoveredGuiOptions = settings.DiscoveredGuiOptions;
        }
        return clone;
    }
}
