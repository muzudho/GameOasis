namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.SelectEntry;

using KifuwarabeGo2026.GameOasis.Application.Profiles;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;
using static KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.SelectEntry.SelectEntryScreenBounds;

/// <summary>［SELECT ENTRY］画面の表示と操作判定を担当します。</summary>
public sealed partial class SelectEntryPresenter
{
    public static SelectEntryPresenter Default { get; } = new();
    private readonly HashSet<string> _visibleClientIdentityPasswords = new(StringComparer.Ordinal);

    private SelectEntryPresenter()
    {
    }

    public bool TryToggleClientIdentityPasswordVisibility(Point point, IReadOnlyList<ClientIdentityProfile> identities)
    {
        for (var index = 0; index < identities.Count; index++)
        {
            var rowBounds = GetManagementIdentityBounds(index);
            if (rowBounds.Bottom > PlayerSelectionClientIdentityListBounds.Bottom - 8) break;
            if (!GetPasswordVisibilityBounds(rowBounds).Contains(point)) continue;

            var id = identities[index].Id;
            if (!_visibleClientIdentityPasswords.Add(id))
                _visibleClientIdentityPasswords.Remove(id);
            return true;
        }
        return false;
    }

    public void Draw(KfwStationeryDrawingTools drawingContext, SelectEntryView view, Point mousePoint)
    {
        var screen = SelectEntryScreen.Default;
        var management = view.Management;
        screen.SelectButton.Label = management ? "CLOSE" : "SELECT";
        screen.CancelButton.IsEnabled = !management;
        var pageCount = Math.Max(1, view.PageCount);
        screen.UpdateState(
            management || view.CanSelect,
            view.HasSelection,
            view.CanDelete,
            view.EntryCount > 1,
            view.PageIndex > 0,
            view.PageIndex < pageCount - 1);
        drawingContext.FillRectangle(new Rectangle(0, 0, drawingContext.ScreenWidth, drawingContext.ScreenHeight), new Color(0, 0, 0, 125));
        drawingContext.FillRectangle(new Rectangle(PlayerSelectionDialogBounds.X + 16, PlayerSelectionDialogBounds.Y + 18, PlayerSelectionDialogBounds.Width, PlayerSelectionDialogBounds.Height), new Color(0, 0, 0, 150));
        drawingContext.FillRectangle(PlayerSelectionDialogBounds, new Color(19, 24, 31, 250));
        drawingContext.DrawRectangle(PlayerSelectionDialogBounds, 2, new Color(116, 145, 146));

        drawingContext.DrawDynamicText(view.Title, new Rectangle(PlayerSelectionDialogBounds.X + 34, PlayerSelectionDialogBounds.Y + 12, 850, 62), new Color(244, 238, 218), .78f);
        drawingContext.DrawText(management ? "Add, edit, remove, and order match entry profiles." : "Select an entry profile for this player. Computer entries use a registered engine profile.", new Vector2(PlayerSelectionDialogBounds.X + 36, PlayerSelectionDialogBounds.Y + 88), new Color(180, 195, 195), 0.38f);
        if (!management) screen.CancelButton.Draw(mousePoint, drawingContext);
        screen.SelectButton.Draw(mousePoint, drawingContext);

        drawingContext.FillRectangle(PlayerSelectionListBounds, new Color(15, 20, 26));
        drawingContext.DrawRectangle(PlayerSelectionListBounds, 1, new Color(67, 84, 92));
        drawingContext.DrawText("ENTRY PROFILES", new Vector2(PlayerSelectionListBounds.X, PlayerSelectionListBounds.Y - 34), new Color(147, 244, 200), 0.34f);
        if (view.EntryCount == 0)
            drawingContext.DrawFittedText(management ? "NO ENTRY PROFILE - ADD ONE BELOW." : "NO ENTRY PROFILE - Register one from TITLE > ENTRY PROFILES.", new Rectangle(PlayerSelectionListBounds.X + 24, PlayerSelectionListBounds.Center.Y - 20, PlayerSelectionListBounds.Width - 48, 40), new Color(255, 211, 138), 0.34f);
        DrawEntryCards(drawingContext, screen, view.VisibleEntries, mousePoint, management);

        drawingContext.FillRectangle(PlayerSelectionClientIdentityListBounds, new Color(15, 20, 26));
        drawingContext.DrawRectangle(PlayerSelectionClientIdentityListBounds, 1, new Color(67, 84, 92));
        drawingContext.DrawText(management ? "HANDLE / PASSWORD / COMMENT" : "CLIENT IDENTITIES", new Vector2(PlayerSelectionClientIdentityListBounds.X, PlayerSelectionClientIdentityListBounds.Y - 34), new Color(147, 244, 200), 0.34f);
        var identities = view.Identities;
        if (management)
        {
            var headingBounds = new Rectangle(PlayerSelectionClientIdentityListBounds.X + 16, PlayerSelectionClientIdentityListBounds.Y + 12, PlayerSelectionClientIdentityListBounds.Width - 32, 34);
            drawingContext.DrawFittedText("HANDLE", new Rectangle(headingBounds.X + 54, headingBounds.Y, 190, headingBounds.Height), new Color(180, 195, 195), 0.32f);
            drawingContext.DrawFittedText("PASSWORD", new Rectangle(headingBounds.X + 260, headingBounds.Y, 170, headingBounds.Height), new Color(180, 195, 195), 0.32f);
            drawingContext.DrawFittedText("COMMENT", new Rectangle(headingBounds.X + 446, headingBounds.Y, headingBounds.Width - 446, headingBounds.Height), new Color(180, 195, 195), 0.32f);
        }
        for (var index = 0; index < identities.Count; index++)
        {
            var identity = identities[index];
            var bounds = management
                ? GetManagementIdentityBounds(index)
                : PlayerSelectionClientIdentityItemBounds(index);
            if (bounds.Bottom > PlayerSelectionClientIdentityListBounds.Bottom - 8) break;
            var selected = index == view.SelectedIdentityIndex;
            drawingContext.DrawDataRowFrame(bounds, active: !management && selected, hovered: !management && bounds.Contains(mousePoint));
            if (management)
            {
                drawingContext.DrawFittedText($"{index + 1}", new Rectangle(bounds.X + 16, bounds.Y + 13, 28, 34), new Color(178, 219, 226), 0.30f);
                drawingContext.DrawFittedText(string.IsNullOrEmpty(identity.LoginName) ? "-" : identity.LoginName, new Rectangle(bounds.X + 54, bounds.Y + 10, 190, 40), Color.White, 0.36f);
                var passwordVisible = _visibleClientIdentityPasswords.Contains(identity.Id);
                var passwordText = string.IsNullOrEmpty(identity.LoginPass)
                    ? "-"
                    : global::GameOasis.Shared.Gui.UniversalForms.FormFields.Display(global::KifuwarabeGo2026.GameOasis.Gui.UniversalForms.EntryRegistrationForm.Definition.Field("ClientIdentityPassword"),identity.LoginPass,passwordVisible,empty: "");
                drawingContext.DrawFittedText(passwordText, new Rectangle(bounds.X + 260, bounds.Y + 10, 132, 40), Color.White, 0.36f);
                DrawEyeButton(GetPasswordVisibilityBounds(bounds), passwordVisible, mousePoint, drawingContext);
                drawingContext.DrawDynamicText(string.IsNullOrEmpty(identity.Comment) ? "-" : identity.Comment, new Rectangle(bounds.X + 446, bounds.Y + 10, bounds.Width - 462, 40), Color.White, 0.34f);
            }
            else
            {
                drawingContext.DrawFittedText(identity.LoginName, new Rectangle(bounds.X + 18, bounds.Y + 8, bounds.Width - 36, 28), Color.White, 0.40f);
                drawingContext.DrawDynamicText(string.IsNullOrEmpty(identity.Comment) ? "COMMENT: -" : $"COMMENT: {identity.Comment}", new Rectangle(bounds.X + 18, bounds.Y + 39, bounds.Width - 36, 22), new Color(180, 195, 195), 0.27f);
            }
        }

        if (management)
        {
            screen.AddButton.Draw(mousePoint, drawingContext);
            screen.DuplicateButton.Draw(mousePoint, drawingContext);
            screen.EditButton.Draw(mousePoint, drawingContext);
            screen.DeleteButton.Draw(mousePoint, drawingContext);
            screen.OrderButton.Draw(mousePoint, drawingContext);
        }
        screen.MatchSettingsButton.IsEnabled = view.ShowMatchSettings;
        if (view.ShowMatchSettings)
            screen.MatchSettingsButton.Draw(mousePoint, drawingContext);
        screen.CheckProtocolButton.IsEnabled = view.ProtocolCheck?.IsEnabled == true;
        if (view.ProtocolCheck is { } check)
        {
            screen.CheckProtocolButton.Label = check.Label;
            screen.CheckProtocolButton.Draw(mousePoint, drawingContext);
        }
        screen.PreviousButton.Draw(mousePoint, drawingContext);
        drawingContext.DrawFittedText($"{view.PageIndex + 1} / {pageCount}", PlayerSelectionPageNumberBounds, new Color(227, 224, 210), 0.44f);
        screen.NextButton.Draw(mousePoint, drawingContext);
    }

    public static void DrawEntryCards(KfwStationeryDrawingTools drawingContext, SelectEntryScreen screen,
        IReadOnlyList<EntryCardView> rows, Point mousePoint, bool management = false)
    {
        for (var slot = 0; slot < Math.Min(rows.Count, SelectEntryScreen.PageSize); slot++)
        {
            var row = rows[slot];
            DrawEntryCard(drawingContext, screen.GetEntryItemBounds(slot), mousePoint, row.Name, row.Detail,
                row.IsComputer, row.Selected, management, row.StatusColor);
        }
    }

    public static void DrawEntryCard(KfwStationeryDrawingTools drawingContext, Rectangle bounds, Point mousePoint,
        string name, string detail, bool isComputer, bool selected, bool management = false, Color? statusColor = null)
    {
        var inspected = management && selected;
        drawingContext.FillRectangle(bounds, selected && !management ? new Color(38, 91, 78) :
            bounds.Contains(mousePoint) ? new Color(42, 53, 61) : new Color(27, 35, 42));
        drawingContext.DrawRectangle(bounds, selected ? 2 : 1, inspected ? new Color(125, 225, 255) :
            selected ? new Color(190, 255, 229) : new Color(73, 91, 98));
        if (inspected)
            drawingContext.DrawSelectionFingerIcon(new Vector2(bounds.X - 42, bounds.Center.Y - 6), 1.15f);
        drawingContext.DrawEntryIcon(new Vector2(bounds.X + 34, bounds.Y + 21));
        drawingContext.DrawDynamicText(name, new Rectangle(bounds.X + 58, bounds.Y + 6, bounds.Width - 78, 32),
            statusColor ?? Color.White, .50f);
        var icon = new Vector2(bounds.X + 66, bounds.Y + 55);
        if (isComputer) drawingContext.DrawEngineIcon(icon);
        else drawingContext.DrawHumanIcon(icon);
        drawingContext.DrawDynamicText(detail, new Rectangle(bounds.X + 90, bounds.Y + 45, bounds.Width - 110, 24),
            statusColor ?? new Color(180, 195, 195), .30f);
    }

    private static Rectangle GetManagementIdentityBounds(int index) =>
        PlayerSelectionClientIdentityItemBounds(index) with
        {
            Y = PlayerSelectionClientIdentityItemBounds(index).Y + 34,
            Height = 62,
        };

    private static Rectangle GetPasswordVisibilityBounds(Rectangle rowBounds) =>
        new(rowBounds.X + 396, rowBounds.Y + 13, 32, 34);

    private static void DrawEyeButton(Rectangle bounds, bool visible, Point mousePoint, KfwStationeryDrawingTools drawingContext)
    {
        new Button(bounds, string.Empty, 0.1f).Draw(mousePoint, drawingContext);
        var color = bounds.Contains(mousePoint) ? new Color(222, 243, 246) : new Color(178, 219, 226);
        var center = new Vector2(bounds.Center.X, bounds.Center.Y);
        drawingContext.DrawLine(new Vector2(bounds.X + 6, center.Y), new Vector2(center.X, visible ? bounds.Y + 7 : center.Y + 2), 2, color);
        drawingContext.DrawLine(new Vector2(center.X, visible ? bounds.Y + 7 : center.Y + 2), new Vector2(bounds.Right - 6, center.Y), 2, color);
        if (visible)
            drawingContext.FillRectangle(new Rectangle(bounds.Center.X - 3, bounds.Center.Y - 3, 6, 6), color);
    }

}
