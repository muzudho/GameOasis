namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>GTP エンジンの GUI オプション編集ダイアログを管理します。</summary>
public sealed partial class GoAppSession
{
    public void OpenGtpEngineRandomMoveSelectionDialog(GtpEngineGuiOptionSpec option)
    {
        if (option.ExternallyManaged) return;
        ActiveGtpEngineComboOption = option;
        var choices = GetActiveGtpEngineComboChoices();
        var current = GetGtpEngineGuiOptionDraft(option);
        var currentIndex = choices.ToList().FindIndex(choice => choice.Value == current && choice.IsEnabled);
        GtpEngineRandomMoveSelectionIndex = currentIndex >= 0 ? currentIndex : Math.Max(0, choices.ToList().FindIndex(choice => choice.IsEnabled));
        GtpEngineRandomMoveSelectionPageIndex = GtpEngineRandomMoveSelectionIndex / GtpEngineComboSelectionPageSize;
        IsGtpEngineRandomMoveSelectionDialogOpen = true;
        ActivateWindow(ActiveWindowId.GtpEngineComboSelection);
    }

    public void SelectGtpEngineRandomMoveItem(int index)
    {
        var choices = GetActiveGtpEngineComboChoices();
        if (index >= 0 && index < choices.Count && choices[index].IsEnabled)
            GtpEngineRandomMoveSelectionIndex = index;
    }

    public int GetGtpEngineGuiOptionsPageCount() => Math.Max(1, (ActiveGtpEngineGuiOptionSpecs.Count + GtpEngineGuiOptionsPageSize - 1) / GtpEngineGuiOptionsPageSize);
    public void MoveGtpEngineGuiOptionsPage(int step) => GtpEngineGuiOptionsPageIndex = Math.Clamp(GtpEngineGuiOptionsPageIndex + step, 0, GetGtpEngineGuiOptionsPageCount() - 1);
    public int GetGtpEngineRandomMoveSelectionPageCount() => Math.Max(1, (GetActiveGtpEngineComboChoices().Count + GtpEngineComboSelectionPageSize - 1) / GtpEngineComboSelectionPageSize);
    public void MoveGtpEngineRandomMoveSelectionPage(int step) => GtpEngineRandomMoveSelectionPageIndex = Math.Clamp(GtpEngineRandomMoveSelectionPageIndex + step, 0, GetGtpEngineRandomMoveSelectionPageCount() - 1);
    public void CancelGtpEngineRandomMoveSelectionDialog()
    {
        IsGtpEngineRandomMoveSelectionDialogOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineComboSelection);
    }

    public void CommitGtpEngineRandomMoveSelectionDialog()
    {
        var choices = GetActiveGtpEngineComboChoices();
        if (ActiveGtpEngineComboOption is { ExternallyManaged: false } option && GtpEngineRandomMoveSelectionIndex >= 0 && GtpEngineRandomMoveSelectionIndex < choices.Count && choices[GtpEngineRandomMoveSelectionIndex].IsEnabled)
        {
            GtpEngineGuiOptionsDialogDraft[option.Id] = choices[GtpEngineRandomMoveSelectionIndex].Value;
            if (IsGtpEngineGuiOptionsDialogOpen && !IsAppProviderGameSettingsDialogOpen)
            {
                DiscoverEngineOptions(GtpEngineGuiOptionsDialogDraft);
                foreach (var discovered in ActiveGtpEngineGuiOptionSpecs.Where(option => !option.ExternallyManaged))
                    GtpEngineGuiOptionsDialogDraft.TryAdd(discovered.Id, discovered.DefaultValue);
            }
        }
        IsGtpEngineRandomMoveSelectionDialogOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineComboSelection);
    }

    public IReadOnlyList<GtpEngineGuiOptionChoice> GetActiveGtpEngineComboChoices()
    {
        if (ActiveGtpEngineComboOption is not { } option) return [];
        return option.Choices ?? option.Values?.Select(value => new GtpEngineGuiOptionChoice(value)).ToArray() ?? [];
    }

    public string GetGtpEngineGuiOptionDraft(GtpEngineGuiOptionSpec option) => option.ExternallyManaged
        ? option.ExternalValue ?? "—"
        : GtpEngineGuiOptionsDialogDraft.GetValueOrDefault(option.Id, option.DefaultValue);

    public void ToggleGtpEngineCheckOption(GtpEngineGuiOptionSpec option)
    {
        SetGtpEngineGuiOptionDraft(option, global::GameOasis.Shared.UniversalForms.FormEditing.ToggleBoolean(GetGtpEngineGuiOptionDraft(option)));
    }

    public void StepGtpEngineSpinOption(GtpEngineGuiOptionSpec option, int step)
    {
        SetGtpEngineGuiOptionDraft(option, global::GameOasis.Shared.UniversalForms.FormEditing.StepInteger(GetGtpEngineGuiOptionDraft(option), step, option.Min, option.Max));
    }

    public void SetGtpEngineGuiOptionDraft(GtpEngineGuiOptionSpec option, string value)
    {
        if (option.ExternallyManaged) return;
        GtpEngineGuiOptionsDialogDraft[option.Id] = global::GameOasis.Shared.UniversalForms.FormEditing.LimitText(value, GtpEngineGuiOptionSpec.MaximumTextLength);
    }

    public void ToggleGtpEngineButtonOption(GtpEngineGuiOptionSpec option)
    {
        var queued = bool.TryParse(GetGtpEngineGuiOptionDraft(option), out var value) && value;
        SetGtpEngineGuiOptionDraft(option, (!queued).ToString().ToLowerInvariant());
    }

    // Kept for compatibility with legacy callers. Entry registration never negotiates a protocol.
    public bool CanEditEntryEngineOptions => false;

    public void OpenEntryEngineOptionsDialog()
    {
        if (!CanEditEntryEngineOptions) return;
        EndPlayerEditField();
        IsEntryEngineOptionsDialogOpen = true;
        var engine = _gtpEngineProfiles[FindGtpEngineIndex(PlayerEditDraft.EngineProfileId)];
        OpenGtpEngineGuiOptionsDialog(CloneEngineWithEntryOptions(engine, PlayerEditDraft).GuiOptions);
    }

    public void ResetGtpEngineGuiOptionDraft(GtpEngineGuiOptionSpec option)
    {
        if (option.ExternallyManaged) return;
        var index = IsEntryEngineOptionsDialogOpen ? FindGtpEngineIndex(PlayerEditDraft.EngineProfileId) : -1;
        if (index >= 0) _entryOptionsReset.Add(option.Id);
        SetGtpEngineGuiOptionDraft(option, index >= 0
            ? _gtpEngineProfiles[index].GetGuiOption(option.Id, option.DefaultValue) : option.DefaultValue);
    }

    public void OpenGtpEngineGuiOptionsDialog()
    {
        if (!IsLobbyEngineSettings && !IsAppProviderGameSettingsDialogOpen) return;
        OpenGtpEngineGuiOptionsDialog(GtpEngineEditDraft.GuiOptions);
    }

    private void OpenGtpEngineGuiOptionsDialog(Dictionary<string, string> values)
    {
        DiscoverEngineOptions(values);
        GtpEngineGuiOptionsDialogDraft = new Dictionary<string, string>(values);
        foreach (var option in ActiveGtpEngineGuiOptionSpecs.Where(option => !option.ExternallyManaged))
            GtpEngineGuiOptionsDialogDraft.TryAdd(option.Id, option.DefaultValue);
        GtpEngineGuiOptionsDialogOriginalDraft = new Dictionary<string, string>(GtpEngineGuiOptionsDialogDraft);
        IsGtpEngineRandomMoveSelectionDialogOpen = false;
        GtpEngineGuiOptionsPageIndex = 0;
        IsGtpEngineGuiOptionsDialogOpen = true;
        ActivateWindow(ActiveWindowId.GtpEngineGuiOptions);
        ActiveGtpEngineEditField = null;
    }

    public void CancelGtpEngineGuiOptionsDialog()
    {
        IsEntryEngineOptionsDialogOpen = false;
        _entryOptionsReset.Clear();
        IsGtpEngineRandomMoveSelectionDialogOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineComboSelection);
        IsGtpEngineGuiOptionsDialogOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineGuiOptions);
        GtpEngineGuiOptionsDialogDraft.Clear();
        GtpEngineGuiOptionsDialogOriginalDraft.Clear();
    }

    public void CommitGtpEngineGuiOptionsDialog()
    {
        if (IsEntryEngineOptionsDialogOpen)
        {
            var index = FindGtpEngineIndex(PlayerEditDraft.EngineProfileId);
            if (index >= 0)
            {
                var engine = _gtpEngineProfiles[index];
                foreach (var option in EntryEngineOptionSpecs.Where(option => !option.ExternallyManaged))
                {
                    var value = GetGtpEngineGuiOptionDraft(option);
                    if (_entryOptionsReset.Contains(option.Id) || value != GtpEngineGuiOptionsDialogOriginalDraft[option.Id])
                    {
                        if (value == engine.GetGuiOption(option.Id, option.DefaultValue))
                            PlayerEditDraft.EngineOptionOverrides.Remove(option.Id);
                        else
                            PlayerEditDraft.EngineOptionOverrides[option.Id] = value;
                    }
                }
            }
            CancelGtpEngineGuiOptionsDialog();
            return;
        }
        GtpEngineEditDraft.GuiOptions = new Dictionary<string, string>(GtpEngineGuiOptionsDialogDraft);
        IsGtpEngineRandomMoveSelectionDialogOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineComboSelection);
        IsGtpEngineGuiOptionsDialogOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineGuiOptions);
        GtpEngineGuiOptionsDialogDraft.Clear();
        GtpEngineGuiOptionsDialogOriginalDraft.Clear();
        GtpEngineEditSaveMessage = "UNSAVED";
        IsGtpEngineEditDirty = true;
    }
}
