namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using System.Collections.Generic;

/// <summary>Read-only state needed by the shared entry registration editor.</summary>
public interface IEntryEditorView
{
    bool IsPlayerEditPanelOpen { get; }
    bool HasPlayerEditChanges { get; }
    EntryProfile PlayerEditDraft { get; }
    bool HasRegisteredEngines { get; }
    string PlayerEditEngineDisplayName { get; }
    IReadOnlyList<ClientIdentityProfile> PlayerEditClientIdentities { get; }
    int ClientIdentityProfileEditIndex { get; }
    EntryProfileEditField? ActivePlayerEditField { get; }
    int PlayerEditCaretIndex { get; }
    int PlayerEditSelectionStart { get; }
    int PlayerEditSelectionLength { get; }
    TextCompositionState PlayerEditComposition { get; }
    string GetPlayerEditFieldText(EntryProfileEditField field);
}

/// <summary>Read-only state needed by the shared client identity editor and selector.</summary>
public interface IClientIdentityEditorView
{
    bool IsClientIdentityProfileEditPanelOpen { get; }
    bool IsClientIdentityProfileSelectionPanelOpen { get; }
    bool IsClientIdentityProfileEditDirty { get; }
    EntryProfile PlayerEditDraft { get; }
    IReadOnlyList<ClientIdentityProfile> GetPlayerClientIdentityProfiles(string playerProfileId);
    bool IsClientIdentityProfileDefault(int index);
    int ClientIdentityProfileSelectionIndex { get; }
    ClientIdentityProfileEditField? ActiveClientIdentityProfileEditField { get; }
    int ClientIdentityProfileEditCaretIndex { get; }
    int ClientIdentityProfileEditSelectionStart { get; }
    int ClientIdentityProfileEditSelectionLength { get; }
    string GetClientIdentityProfileEditField(ClientIdentityProfileEditField field);
    bool IsQuickClientIdentitySelectionPanelOpen { get; }
    IReadOnlyList<ClientIdentityProfile> QuickClientIdentityTargets { get; }
    string QuickClientIdentityServiceLabel { get; }
    int QuickClientIdentitySelectionIndex { get; }
}
public enum EntryProfileEditField
{
    DisplayName,
    Identifier,
    ClientIdentityHandle,
    ClientIdentityPassword,
    ClientIdentityComment,
}

public enum ClientIdentityProfileEditField { DisplayName, LoginName, LoginPass, Comment }
