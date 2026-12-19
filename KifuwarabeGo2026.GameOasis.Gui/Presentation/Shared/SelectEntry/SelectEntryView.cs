namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.SelectEntry;

using System.Collections.Generic;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using Microsoft.Xna.Framework;

public sealed record EntryCardView(string Name, string Detail, bool IsComputer, bool Selected, Color? StatusColor = null);

public sealed record EntryProtocolCheckView(string Label, bool IsEnabled);

/// <summary>Presentation state supplied by the caller for the common entry selection dialog.</summary>
public sealed record SelectEntryView(
    string Title,
    bool Management,
    IReadOnlyList<EntryCardView> VisibleEntries,
    IReadOnlyList<ClientIdentityProfile> Identities,
    int SelectedIdentityIndex,
    int PageIndex,
    int PageCount,
    int EntryCount,
    bool CanSelect,
    bool HasSelection,
    bool CanDelete,
    bool ShowMatchSettings,
    EntryProtocolCheckView? ProtocolCheck = null);
