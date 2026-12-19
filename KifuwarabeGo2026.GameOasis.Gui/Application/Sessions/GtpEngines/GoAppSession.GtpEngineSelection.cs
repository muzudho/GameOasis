namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using KifuwarabeGo2026.Reference.PlayerEngine.Go.GtpExtensions.Engines;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>ローカル対局・CGOSに割り当てるGTPエンジンを選択します。</summary>
public sealed partial class GoAppSession
{
    public bool IsProtocolNeutralEngineSelection => EngineSelectionPurpose is GtpEngineSelectionPurpose.Management or GtpEngineSelectionPurpose.PlayerEdit;
    public bool CanOpenLobbyEngineSettings => !IsProtocolNeutralEngineSelection && !IsGtpEngineSelectionForAppProvider && !IsGtpEngineCompatibilityLoading &&
        GtpEngineDialogSelectionIndex >= 0 && GtpEngineDialogSelectionIndex < _gtpEngineProfiles.Count && CanCommitGtpEngineSelection;

    public bool IsGtpEngineCompatibilityLoading { get; private set; }

    public void OpenPlayerEditGtpEngineSelectionDialog()
    {
        IsGtpEngineSelectionForCgos = false;
        EngineSelectionPurpose = GtpEngineSelectionPurpose.PlayerEdit;
        GtpEngineSelectionAppId = "play";
        OpenGtpEngineSelectionDialogCore(GoStone.Black);
    }

    public void OpenGtpEngineManagementDialog()
    {
        IsGtpEngineSelectionForCgos = false;
        EngineSelectionPurpose = GtpEngineSelectionPurpose.Management;
        GtpEngineSelectionAppId = "";
        OpenGtpEngineSelectionDialogCore(GoStone.Empty);
    }

    private void OpenGtpEngineSelectionDialogCore(GoStone stone)
    {
        if (EngineSelectionPurpose is not (GtpEngineSelectionPurpose.AppProvider or GtpEngineSelectionPurpose.PlayerEdit or GtpEngineSelectionPurpose.Management) &&
            stone is not (GoStone.Black or GoStone.White))
        {
            throw new ArgumentOutOfRangeException(nameof(stone), stone, "GTP engine can be selected only for black or white.");
        }

        if (IsProtocolNeutralEngineSelection)
        {
            IsGtpEngineCompatibilityLoading = false;
            _gtpEngineAppCompatibilities.Clear();
            _gtpEngineAppCompatibilities.AddRange(_gtpEngineProfiles.Select(_ => new GtpEngineAppCompatibility(GtpEngineAppCompatibilityKind.Supported, "REGISTERED")));
        }
        IsTournamentRulesSelectionDialogOpen = false;
        DeactivateWindow(ActiveWindowId.TournamentRulesSelection);
        IsTournamentRulesAddPanelOpen = false;
        DeactivateWindow(ActiveWindowId.TournamentRulesEdit);
        IsTournamentRulesDeleteConfirmationOpen = false;
        DeactivateWindow(ActiveWindowId.TournamentRulesDeleteConfirmation);
        IsGtpEngineEditPanelOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineEdit);
        IsGtpEngineAddPanelMode = false;
        IsGtpEngineSelectionDialogOpen = true;
        ActivateWindow(ActiveWindowId.GtpEngineSelection);
        IsGtpEngineDeleteConfirmationOpen = false;
        GtpEngineSelectionTargetStone = stone;
        var selectedIndex = SelectedGtpEngineIndex;
        if (EngineSelectionPurpose == GtpEngineSelectionPurpose.LocalPlayer &&
            !CanSelectGtpEngineForCurrentApp(selectedIndex))
        {
            if (stone == GoStone.Black)
                SelectedBlackGtpEngineIndex = -1;
            else
                SelectedWhiteGtpEngineIndex = -1;
            selectedIndex = -1;
        }

        if (EngineSelectionPurpose == GtpEngineSelectionPurpose.Management)
            selectedIndex = _gtpEngineProfiles.Count > 0 ? 0 : -1;
        GtpEngineDialogSelectionIndex = EngineSelectionPurpose is GtpEngineSelectionPurpose.AppProvider or GtpEngineSelectionPurpose.PlayerEdit or GtpEngineSelectionPurpose.Management or GtpEngineSelectionPurpose.CgosPlayer
            ? selectedIndex >= 0 && selectedIndex < _gtpEngineProfiles.Count ? selectedIndex : -1
            : CanSelectGtpEngineForCurrentApp(selectedIndex) ? selectedIndex : -1;
        GtpEngineSelectionPageIndex = Math.Max(0, selectedIndex) / GtpEngineSelectionPageSize;
    }

    public void SelectGtpEngineDialogItem(int index)
    {
        if (index < 0 || index >= _gtpEngineProfiles.Count)
            throw new ArgumentOutOfRangeException(nameof(index), index, "GTP engine index is out of range.");
        var selector = GetEngineSelector();
        var displayIndex = IsGtpEngineSelectionForCgos ? Array.IndexOf(CgosEngineSelectionOrder, index) : index;
        if (selector.Inspect(displayIndex)) GtpEngineDialogSelectionIndex = index;
    }

    public int GetEngineCatalogIndex(int displayIndex) =>
        IsGtpEngineSelectionForCgos ? CgosEngineSelectionOrder[displayIndex] : displayIndex;

    public void CommitGtpEngineSelectionDialog()
    {
        if (!CanCommitGtpEngineSelection)
            return;

        if (EngineSelectionPurpose == GtpEngineSelectionPurpose.AppProvider)
            SelectAppProviderEngine(GtpEngineDialogSelectionIndex);
        else if (EngineSelectionPurpose == GtpEngineSelectionPurpose.PlayerEdit)
            SetPlayerEditEngineProfile(_gtpEngineProfiles[GtpEngineDialogSelectionIndex].Id);
        else
            SelectGtpEngine(GtpEngineSelectionTargetStone, GtpEngineDialogSelectionIndex);
        IsGtpEngineSelectionDialogOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineSelection);
        CloseGtpEngineDeleteConfirmation();
    }

    public void CancelGtpEngineSelectionDialog()
    {
        IsGtpEngineSelectionDialogOpen = false;
        DeactivateWindow(ActiveWindowId.GtpEngineSelection);
        CloseGtpEngineDeleteConfirmation();
    }

    public void MoveGtpEngineSelectionPage(int step)
    {
        var selector = GetEngineSelector();
        selector.MovePage(step);
        GtpEngineSelectionPageIndex = selector.Page;
    }

    public bool CanDeleteSelectedGtpEngine =>
        _gtpEngineProfiles.Count > 1 &&
        GtpEngineDialogSelectionIndex >= 0 &&
        GtpEngineDialogSelectionIndex < _gtpEngineProfiles.Count;

    public int SelectedGtpEngineIndex => EngineSelectionPurpose switch
    {
        GtpEngineSelectionPurpose.AppProvider => SelectedAppProviderEngineIndex,
        GtpEngineSelectionPurpose.CgosPlayer => GetSelectedCgosGtpEngineIndex(GtpEngineSelectionTargetStone) ?? -1,
        GtpEngineSelectionPurpose.PlayerEdit => FindGtpEngineIndex(PlayerEditDraft.EngineProfileId),
        _ => GtpEngineSelectionTargetStone == GoStone.Black ? SelectedBlackGtpEngineIndex : SelectedWhiteGtpEngineIndex,
    };

    public bool CanCommitGtpEngineSelection => IsProtocolNeutralEngineSelection
        ? GtpEngineDialogSelectionIndex >= 0 && GtpEngineDialogSelectionIndex < _gtpEngineProfiles.Count
        : CanSelectGtpEngineForCurrentApp(GtpEngineDialogSelectionIndex);
}
