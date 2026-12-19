using GameOasis.Shared.EngineSelector;
using GameOasis.Shared.Gui.EngineSelector;
using global::StationeryUI.Platform;
namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.GtpEngine;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.CatalogOrder;
using KifuwarabeGo2026.GameOasis.Gui.Presentation;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.LinkUnderline;
using StationeryUI.MonoGame.Controls.Shared.Underline;

using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.Reference.PlayerEngine.Go.GtpExtensions.InitialPosition;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.SelectEntry;
using StationeryUI.MonoGame.Controls.StickyNote;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StationeryUI.MonoGame.Controls.ActionBadge;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.PopupFilePathTooltip;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.RightSidePanel;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.LocalMatch;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.HeadUpDisplay;

/// <summary>
/// ［エンジン選択画面］
/// </summary>
public sealed class GtpEngineRenderer
{
    private const int AddPanelControlX = 626;
    private readonly Dictionary<string, Texture2D> _dynamicOptionTextTextures = [];
    private readonly GraphicsDevice _graphicsDevice;
    private readonly SpriteBatch _spriteBatch;
    private readonly SpriteFont _font;
    private readonly ITextRasterizer _textRasterizer;
    private readonly LinkUnderline _gtpEngineOptionLinkUnderline = new(
        new RoundUnderline { TopOffset = -4, Thickness = 4, Radius = 2 });
    private readonly ActionBadgeComponent _changeActionBadge = ActionBadgeComponent.Create("CHANGE", Rectangle.Empty);
    private readonly ActionBadgeComponent _editActionBadge = ActionBadgeComponent.Create("EDIT", Rectangle.Empty);
    private KfwStationeryDrawingTools _drawingContext = null!;
    private HeadUpDisplayComponent HeadUpDisplay { get; } = HeadUpDisplayComponent.Default;

    public GtpEngineRenderer(GraphicsDevice graphicsDevice, SpriteBatch spriteBatch, SpriteFont font, ITextRasterizer textRasterizer)
    {
        _graphicsDevice = graphicsDevice;
        _spriteBatch = spriteBatch;
        _font = font;
        _textRasterizer = textRasterizer;
    }

    public void Draw(KfwStationeryDrawingTools drawingContext, GoAppSession session, Point mousePoint)
    {
        _drawingContext = drawingContext;
        DrawGtpEngineSelectionDialog(session, mousePoint);
        DrawGtpEngineEditPanel(session, mousePoint);
        if (session.IsGtpEngineGuiOptionsDialogOpen)
            DrawGtpEngineGuiOptionsDialog(session, mousePoint);
    }

    public int GetGtpEngineEditPanelCaretIndex(Point point, GtpEngineProfileEditField field, string text) =>
        _drawingContext.GetTextCaretIndex(point.X, text, GtpEngineEditPanelFieldTextBounds(field), 0.42f);


    public static bool GetGtpEngineSelectionDialogOkButtonHit(Point point) =>
        GtpEngineSelectionDialogOkButtonBounds.Contains(point);


    public static bool GetGtpEngineSelectionDialogCancelButtonHit(Point point) =>
        GtpEngineSelectionDialogCancelButtonBounds.Contains(point);


    public static bool GetGtpEngineSelectionDialogAddButtonHit(Point point) =>
        GtpEngineSelectionDialogAddButtonBounds.Contains(point);


    public static bool GetGtpEngineSelectionDialogEditButtonHit(Point point) =>
        GtpEngineSelectionDialogEditButtonBounds.Contains(point);


    public static bool GetGtpEngineSelectionDialogDuplicateButtonHit(Point point) =>
        GtpEngineSelectionDialogDuplicateButtonBounds.Contains(point);


    public static bool GetGtpEngineSelectionDialogDeleteButtonHit(Point point, bool enabled) =>
        enabled && GtpEngineSelectionDialogDeleteButtonBounds.Contains(point);

    public static bool GetGtpEngineSelectionDialogOrderButtonHit(Point point) =>
        GtpEngineSelectionDialogOrderButtonBounds.Contains(point);


    public static bool GetGtpEngineDeleteConfirmationConfirmButtonHit(Point point) =>
        GtpEngineDeleteConfirmationConfirmButtonBounds.Contains(point);


    public static bool GetGtpEngineDeleteConfirmationCancelButtonHit(Point point) =>
        GtpEngineDeleteConfirmationCancelButtonBounds.Contains(point);


    public static bool GetGtpEngineEditPanelCloseButtonHit(Point point) =>
        GtpEngineEditPanelCloseButtonBounds.Contains(point);


    public static bool GetGtpEngineEditPanelSaveButtonHit(Point point) =>
        GtpEngineEditPanelSaveButtonBounds.Contains(point);


    public static bool GetGtpEngineEditPanelFileBrowseButtonHit(Point point) =>
        GtpEngineEditPanelFileBrowseButtonBounds.Contains(point);


    public static bool GetGtpEngineEditPanelWorkingDirectoryBrowseButtonHit(Point point) =>
        GtpEngineEditPanelWorkingDirectoryBrowseButtonBounds.Contains(point);


    public static bool GetGtpEngineEditPanelLogButtonHit(Point point) =>
        GtpEngineEditPanelLogButtonBounds.Contains(point);

    public static bool GetGtpEngineEditPanelInitialPositionProfileButtonHit(Point point) =>
        GtpEngineEditPanelInitialPositionProfileButtonBounds.Contains(point);

    public static bool GetGtpEngineEditPanelInitialPositionMethodButtonHit(Point point) =>
        GtpEngineEditPanelInitialPositionMethodButtonBounds.Contains(point);


    public static bool GetGtpEngineEditPanelGuiOptionsButtonHit(Point point) =>
        GtpEngineEditPanelGuiOptionsButtonBounds.Contains(point);


    public static bool GetGtpEngineGuiOptionsDialogOkButtonHit(Point point) =>
        GtpEngineGuiOptionsDialogOkButtonBounds.Contains(point);


    public static bool GetGtpEngineGuiOptionsDialogCancelButtonHit(Point point) =>
        GtpEngineGuiOptionsDialogCancelButtonBounds.Contains(point);


    public static (int Index, int Action)? GetGtpEngineGuiOptionControlHit(Point point, GoAppSession session)
    {
        var start = session.GtpEngineGuiOptionsPageIndex * GoAppSession.GtpEngineGuiOptionsPageSize;
        for (var slot = 0; slot < GoAppSession.GtpEngineGuiOptionsPageSize; slot++)
        {
            var index = start + slot;
            if (index >= session.ActiveGtpEngineGuiOptionSpecs.Count) break;
            var option = session.ActiveGtpEngineGuiOptionSpecs[index];
            if (option.ExternallyManaged) continue;
            if (CanResetOption(session, option) && GtpEngineGuiOptionDefaultButtonBounds(slot).Contains(point)) return (index, 3);
            if (GtpEngineGuiOptionValueBounds(slot).Contains(point)) return (index, option.Type == "spin" ? 2 : 0);
        }
        return null;
    }

    public static bool GetGtpEngineRandomMoveSelectionDialogCancelButtonHit(Point point) =>
        GtpEngineRandomMoveSelectionDialogCancelButtonBounds.Contains(point);

    public static bool GetGtpEngineRandomMoveSelectionDialogSelectButtonHit(Point point) =>
        GtpEngineRandomMoveSelectionDialogSelectButtonBounds.Contains(point);

    public static int? GetGtpEngineRandomMoveSelectionDialogItemHit(Point point, GoAppSession session)
    {
        var choices = session.GetActiveGtpEngineComboChoices();
        var startIndex = session.GtpEngineRandomMoveSelectionPageIndex * GoAppSession.GtpEngineComboSelectionPageSize;
        for (var slot = 0; slot < GoAppSession.GtpEngineComboSelectionPageSize; slot++)
        {
            var index = startIndex + slot;
            if (index >= choices.Count) break;
            if (GtpEngineRandomMoveSelectionDialogItemBounds(slot).Contains(point)) return index;
        }
        return null;
    }

    public static int? GetGtpEngineGuiOptionsDialogPagerStep(Point point) =>
        GetPagerStep(point, GtpEngineGuiOptionsPreviousPageButtonBounds, GtpEngineGuiOptionsNextPageButtonBounds);

    public static int? GetGtpEngineRandomMoveSelectionDialogPagerStep(Point point) =>
        GetPagerStep(point, GtpEngineRandomMoveSelectionPreviousPageButtonBounds, GtpEngineRandomMoveSelectionNextPageButtonBounds);

    private static int? GetPagerStep(Point point, Rectangle previousBounds, Rectangle nextBounds)
    {
        if (previousBounds.Contains(point)) return -1;
        return nextBounds.Contains(point) ? 1 : null;
    }


    public static GtpEngineProfileEditField? GetGtpEngineEditPanelFieldHit(Point point)
    {
        foreach (var field in GtpEngineEditableTextFields)
        {
            if (GtpEngineEditPanelFieldTextBounds(field).Contains(point))
            {
                return field;
            }
        }

        return null;
    }


    public static bool GetGtpEngineSelectionDialogPreviousPageButtonHit(Point point) =>
        GtpEngineSelectionDialogPreviousPageButtonBounds.Contains(point);


    public static bool GetGtpEngineSelectionDialogNextPageButtonHit(Point point) =>
        GtpEngineSelectionDialogNextPageButtonBounds.Contains(point);


    public static int? GetGtpEngineSelectionDialogListItemHit(Point point, GoAppSession session)
    {
        return EngineSelectorScreen.HitItem(point, session.GetEngineSelector()) is { } index
            ? session.GetEngineCatalogIndex(index) : null;
    }


    public static bool TryGetGtpEngineSelectionDialogPathCopyText(Point point, GoAppSession session, out string text)
    {
        text = "";
        if (session.GetEngineSelector().PropertiesPage != 0) return false;
        var selectedIndex = session.GtpEngineDialogSelectionIndex;
        if (selectedIndex < 0 || selectedIndex >= session.GtpEngineProfiles.Count)
        {
            return false;
        }

        var profile = session.GtpEngineProfiles[selectedIndex];

        if (PopupFilePathTooltip.TryGetCopyText(
                StickyNoteScreenId.GtpEngineSelection,
                StickyNoteKind.GtpEnginePathHint,
                GtpEngineSelectionDialogPropertyRowBounds(1),
                profile.ExecutablePath,
                point,
                out text)) return true;

        if (PopupFilePathTooltip.TryGetCopyText(
                StickyNoteScreenId.GtpEngineSelection,
                StickyNoteKind.GtpEnginePathHint,
                GtpEngineSelectionDialogPropertyRowBounds(2),
                profile.WorkingDirectoryModel.DisplayValue,
                point,
                out text)) return true;

        return false;
    }


    public static bool GetBlackGtpEngineBrowseButtonHit(Point point) =>
        PlayerSelectorLayout.CreateComputerEngineSelector(LocalMatchScreen.SetupBlackEngineButtonY).ContainsBrowseButton(point);


    public static bool GetWhiteGtpEngineBrowseButtonHit(Point point) =>
        PlayerSelectorLayout.CreateComputerEngineSelector(LocalMatchScreen.SetupWhiteEngineButtonY).ContainsBrowseButton(point);

    public static bool GetPonnukiBlackGtpEngineBrowseButtonHit(Point point) =>
        PlayerSelectorLayout.CreateComputerEngineSelector(LocalMatchIntermissionRightSidePanel.BlackEngineButtonY).ContainsBrowseButton(point);

    public static bool GetPonnukiWhiteGtpEngineBrowseButtonHit(Point point) =>
        PlayerSelectorLayout.CreateComputerEngineSelector(LocalMatchIntermissionRightSidePanel.WhiteEngineButtonY).ContainsBrowseButton(point);


    private void DrawGtpEngineSelectionDialog(GoAppSession session, Point mousePoint)
    {
        if (!session.IsGtpEngineSelectionDialogOpen)
        {
            return;
        }

        EngineSelectorScreen.Draw(_drawingContext, session.GetEngineSelector(), mousePoint);
        if (!session.IsGtpEngineCompatibilityLoading)
            DrawGtpEngineSelectionPathTooltips(session, mousePoint);
        DrawGtpEngineDeleteConfirmation(session, mousePoint);
        CatalogOrderPresenter.Default.Draw(_drawingContext,
            session.GtpEngineOrderEditor,
            "ENGINES",
            mousePoint,
            profile => profile.DisplayName,
            profile => string.IsNullOrWhiteSpace(profile.ExecutablePath) ? "EXECUTABLE NOT SET" : Path.GetFileName(profile.ExecutablePath),
            _ => true);
    }

    private void DrawGtpEngineEditPanel(GoAppSession session, Point mousePoint)
    {
        if (!session.IsGtpEngineEditPanelOpen)
        {
            return;
        }

        if (session.IsLobbyEngineSettings)
        {
            FillRect(new Rectangle(0, 0, _drawingContext.ScreenWidth, _drawingContext.ScreenHeight), new Color(0, 0, 0, 105));
            FillRect(new Rectangle(GtpEngineEditPanelBounds.X + 18, GtpEngineEditPanelBounds.Y + 20, GtpEngineEditPanelBounds.Width, GtpEngineEditPanelBounds.Height), new Color(0, 0, 0, 145));
            FillRect(GtpEngineEditPanelBounds, new Color(19, 24, 31, 248));
            DrawRect(GtpEngineEditPanelBounds, 2, new Color(116, 145, 146));

            DrawText("GO PARTICIPATION SETTINGS", new Vector2(GtpEngineEditPanelBounds.X + 30, GtpEngineEditPanelBounds.Y + 24), new Color(244, 238, 218), 0.78f);
            DrawButton(GtpEngineEditPanelCloseButtonBounds, "DISCARD", false, mousePoint, enabled: session.IsGtpEngineEditDirty, scale: 0.30f);
            DrawButton(GtpEngineEditPanelSaveButtonBounds, session.IsGtpEngineEditDirty ? "SAVE & CLOSE" : "CLOSE", false, mousePoint,
                scale: session.IsGtpEngineEditDirty ? 0.27f : 0.34f);
        }

        if (!session.IsLobbyEngineSettings)
        {
            var form = EngineSelectorForms.Registration;
            var fields = form.Fields.ToArray();
            var activeIndex = session.ActiveGtpEngineEditField is { } activeField
                ? Array.FindIndex(fields, field => field.Id == activeField.ToString()) : (int?)null;
            EngineSelectorScreen.DrawEditor(_drawingContext, session.IsGtpEngineAddPanelMode ? "ADD ENGINE" : "EDIT ENGINE", form,
                i => session.GetGtpEngineEditFieldText(Enum.Parse<GtpEngineProfileEditField>(fields[i].Id)),
                new(activeIndex, session.GtpEngineEditCaretIndex, session.GtpEngineEditSelectionStart, session.GtpEngineEditSelectionLength),
                mousePoint, session.IsGtpEngineEditDirty);
            foreach (var definition in fields)
            {
                var field = Enum.Parse<GtpEngineProfileEditField>(definition.Id);
                var box = GtpEngineEditPanelFieldTextBounds(field);
                var active = field == session.ActiveGtpEngineEditField;
                if (GtpEngineEditableTextFields.Contains(field))
                {
                    DrawTabNavigationHint(GtpEngineEditPanelFieldRowBounds(field), Array.IndexOf(GtpEngineEditableTextFields, field),
                        session.ActiveGtpEngineEditField is { } current ? Array.IndexOf(GtpEngineEditableTextFields, current) : -1,
                        GtpEngineEditableTextFields.Length);
                    DrawEditableTextEditHint(active, box.Contains(mousePoint), box);
                }
                else if (box.Contains(mousePoint) && !active)
                {
                    _changeActionBadge.SetAnchorBounds(box);
                    _changeActionBadge.Show();
                    _changeActionBadge.Draw(_drawingContext);
                }
            }
        }
        else DrawText(session.GtpEngineEditDraft.DisplayName, new Vector2(AddPanelControlX, 300), Color.White, 0.5f);

        if (session.IsLobbyEngineSettings)
        {
            DrawButton(GtpEngineEditPanelGuiOptionsButtonBounds, "ENGINE OPTIONS", false, mousePoint, scale: 0.32f);

            var initialPositionBounds = GtpEngineEditPanelInitialPositionRowBounds;
            DrawDataRowFrame(initialPositionBounds);
            DrawUiLabel(UiLabel.InCompactRow("POSITION", initialPositionBounds));
            DrawButton(
                GtpEngineEditPanelInitialPositionProfileButtonBounds,
                $"PROFILE {FormatInitialPositionProfile(session.GtpEngineEditDraft.InitialPositionProfileId)}",
                false,
                mousePoint,
                scale: 0.28f);
            DrawButton(
                GtpEngineEditPanelInitialPositionMethodButtonBounds,
                $"METHOD {FormatInitialPositionMethod(session.GtpEngineEditDraft.InitialPositionManualPreferredMethod)}",
                false,
                mousePoint,
                scale: 0.27f);

            var logBounds = GtpEngineEditPanelLogRowBounds;
            DrawDataRowFrame(logBounds);
            DrawUiLabel(UiLabel.InCompactRow("GTP LOG", logBounds));
            DrawButton(GtpEngineEditPanelLogButtonBounds, session.GtpEngineEditDraft.EnableGtpLog ? "ON" : "OFF", session.GtpEngineEditDraft.EnableGtpLog, mousePoint, scale: 0.42f);
        }
        else DrawText("Protocol and game settings are configured in the match lobby.",
            new Vector2(AddPanelControlX, 620), new Color(180, 195, 195), 0.34f);

        if (!string.IsNullOrWhiteSpace(session.GtpEngineEditWarning))
        {
            DrawFittedText(session.GtpEngineEditWarning, new Rectangle(GtpEngineEditPanelBounds.X + 90, GtpEngineEditPanelBounds.Bottom - 76, GtpEngineEditPanelBounds.Width - 180, 28), new Color(255, 183, 146), 0.32f);
        }

        DrawGtpEngineGuiOptionsDialog(session, mousePoint);
    }

    private static string FormatInitialPositionProfile(string? id) =>
        string.IsNullOrWhiteSpace(id) ? "AUTO" : id.Trim().ToUpperInvariant();

    private static string FormatInitialPositionMethod(InitialPositionMethod? method) => method switch
    {
        null => "AUTO",
        InitialPositionMethod.FixedHandicap => "FIXED",
        InitialPositionMethod.SetFreeHandicap => "FREE",
        InitialPositionMethod.LoadSgf => "LOAD SGF",
        InitialPositionMethod.KifuwarabeAtomicSetup => "ATOMIC",
        InitialPositionMethod.SequentialPlay => "PLAY",
        _ => method.ToString()!.ToUpperInvariant(),
    };


    /// <summary>
    /// GTPエンジンが公開するGUIオプションの編集ダイアログを描画します。
    /// </summary>
    private void DrawGtpEngineGuiOptionsDialog(GoAppSession session, Point mousePoint)
    {
        if (!session.IsGtpEngineGuiOptionsDialogOpen) return;

        FillRect(new Rectangle(0, 0, _drawingContext.ScreenWidth, _drawingContext.ScreenHeight), new Color(0, 0, 0, 115));
        FillRect(new Rectangle(GtpEngineGuiOptionsDialogBounds.X + 14, GtpEngineGuiOptionsDialogBounds.Y + 16, GtpEngineGuiOptionsDialogBounds.Width, GtpEngineGuiOptionsDialogBounds.Height), new Color(0, 0, 0, 150));
        FillRect(GtpEngineGuiOptionsDialogBounds, new Color(24, 29, 36, 252));
        DrawRect(GtpEngineGuiOptionsDialogBounds, 2, new Color(116, 145, 146));

        DrawText(session.IsAppProviderGameSettingsDialogOpen ? "GAME SETTINGS" : "ENGINE OPTIONS", new Vector2(GtpEngineGuiOptionsDialogBounds.X + 30, GtpEngineGuiOptionsDialogBounds.Y + 24), new Color(244, 238, 218), 0.72f);
        var help = session.IsAppProviderGameSettingsDialogOpen ? "PONNUKI / PROVIDER settings are sent when the game starts."
            : session.IsEntryEngineOptionsDialogOpen ? "Entry overrides. INHERIT uses the registered engine value."
            : "Settings are sent when the engine starts.";
        DrawText(help, new Vector2(GtpEngineGuiOptionsDialogBounds.X + 32, GtpEngineGuiOptionsDialogBounds.Y + 82), new Color(180, 195, 195), 0.4f);
        DrawText("Text values (max 10000 characters)", new Vector2(GtpEngineGuiOptionsDialogBounds.X + 32, GtpEngineGuiOptionsDialogBounds.Y + 116), new Color(118, 139, 143), 0.3f);

        var startIndex = session.GtpEngineGuiOptionsPageIndex * GoAppSession.GtpEngineGuiOptionsPageSize;
        for (var slot = 0; slot < GoAppSession.GtpEngineGuiOptionsPageSize; slot++)
        {
            var index = startIndex + slot;
            if (index >= session.ActiveGtpEngineGuiOptionSpecs.Count) break;
            DrawGtpEngineGuiOptionRow(session, session.ActiveGtpEngineGuiOptionSpecs[index], slot, mousePoint);
        }

        DrawPager(
            session.GtpEngineGuiOptionsPageIndex,
            session.GetGtpEngineGuiOptionsPageCount(),
            GtpEngineGuiOptionsPreviousPageButtonBounds,
            GtpEngineGuiOptionsNextPageButtonBounds,
            GtpEngineGuiOptionsPageLabelBounds,
            mousePoint);

        DrawButton(GtpEngineGuiOptionsDialogCancelButtonBounds, "DISCARD", false, mousePoint, enabled: session.IsGtpEngineGuiOptionsDialogDirty, scale: 0.30f);
        DrawButton(GtpEngineGuiOptionsDialogOkButtonBounds, session.IsGtpEngineGuiOptionsDialogDirty ? "SAVE & CLOSE" : "CLOSE", false, mousePoint,
            scale: session.IsGtpEngineGuiOptionsDialogDirty ? 0.25f : 0.34f);
        DrawGtpEngineGuiOptionValueTooltip(session, mousePoint);
        DrawGtpEngineRandomMoveSelectionDialog(session, mousePoint);
    }

    private void DrawGtpEngineGuiOptionRow(GoAppSession session, GtpEngineGuiOptionSpec option, int slot, Point mousePoint)
    {
        var row = GtpEngineGuiOptionRowBounds(slot);
        var value = session.GetGtpEngineGuiOptionDraft(option);
        var valueBounds = GtpEngineGuiOptionValueBounds(slot);
        DrawDynamicOptionText(option.Label, new Rectangle(row.X + 16, row.Y + 8, valueBounds.X - row.X - 28, row.Height - 16), new Color(180, 195, 195), 0.36f);
        var field = option.ToFormField();
        global::GameOasis.Shared.Gui.UniversalForms.FormRowRenderer.DrawValue(field, value, valueBounds,
            option.Type == "button" && bool.TryParse(value, out var queued) && queued,
            (bounds, label, active, scale) => DrawButton(bounds, label, active, mousePoint, scale: scale),
            DrawDynamicOptionText, FillRect,
            (definition, bounds) =>
            {
                _gtpEngineOptionLinkUnderline.Bounds = bounds;
                _gtpEngineOptionLinkUnderline.SetActionBadge(ActionBadgeComponent.Create(global::GameOasis.Shared.Gui.UniversalForms.FormRowRenderer.ActionLabel(definition.Type), bounds, 0.30f));
                _gtpEngineOptionLinkUnderline.UpdatePointer(mousePoint);
                _gtpEngineOptionLinkUnderline.Draw(_drawingContext);
            });
        if (option.ExternallyManaged)
        {
            DrawDynamicOptionText("［外部管理］", GtpEngineGuiOptionWideButtonBounds(slot), new Color(185, 204, 215), 0.32f);
            return;
        }
        if (option.Type == "button") return;
        if (option.Type == "spin" && option.Min is { } min && option.Max is { } max)
            DrawFittedText($"{min} .. {max}", new Rectangle(valueBounds.Right + 12, valueBounds.Y + 10, 126, 28), new Color(118, 139, 143), 0.24f);
        if (CanResetOption(session, option) && row.Contains(mousePoint))
            DrawButton(GtpEngineGuiOptionDefaultButtonBounds(slot), session.IsEntryEngineOptionsDialogOpen ? "INHERIT" : "DEFAULT", false, mousePoint, scale: 0.3f);
    }

    private static bool CanResetOption(GoAppSession session, GtpEngineGuiOptionSpec option) =>
        option.Type != "button" && (session.IsEntryEngineOptionsDialogOpen || option.Type != "string");

    private void DrawGtpEngineGuiOptionValueTooltip(GoAppSession session, Point mousePoint)
    {
        var startIndex = session.GtpEngineGuiOptionsPageIndex * GoAppSession.GtpEngineGuiOptionsPageSize;
        for (var slot = 0; slot < GoAppSession.GtpEngineGuiOptionsPageSize; slot++)
        {
            var index = startIndex + slot;
            if (index >= session.ActiveGtpEngineGuiOptionSpecs.Count) break;
            var option = session.ActiveGtpEngineGuiOptionSpecs[index];
            if (option.ExternallyManaged && GtpEngineGuiOptionRowBounds(slot).Contains(mousePoint))
            {
                var bounds = GtpEngineGuiOptionTooltipBounds;
                DrawGtpEngineGuiOptionTooltipFrame();
                DrawDynamicOptionText("このエンジンオプションは、別のアプリケーションに管理されています。",
                    new Rectangle(bounds.X + 18, bounds.Y + 16, bounds.Width - 36, 30), Color.White, 0.38f);
                DrawDynamicOptionText("この GUI からは編集できません。",
                    new Rectangle(bounds.X + 18, bounds.Y + 51, bounds.Width - 36, 30), Color.White, 0.38f);
                return;
            }
            if (option.Type is not ("string" or "filename") || !GtpEngineGuiOptionValueBounds(slot).Contains(mousePoint)) continue;
            var value = session.GetGtpEngineGuiOptionDraft(option);
            if (value.Length <= 28) continue;

            DrawGtpEngineGuiOptionTooltipFrame();
            DrawText(option.Label, new Vector2(GtpEngineGuiOptionTooltipBounds.X + 18, GtpEngineGuiOptionTooltipBounds.Y + 12), new Color(180, 195, 195), 0.32f);
            DrawDynamicOptionText(string.IsNullOrEmpty(value) ? "<empty>" : AbbreviateOptionValue(value, 100), new Rectangle(GtpEngineGuiOptionTooltipBounds.X + 18, GtpEngineGuiOptionTooltipBounds.Y + 42, GtpEngineGuiOptionTooltipBounds.Width - 36, 42), Color.White, 0.38f);
            return;
        }
    }

    private void DrawGtpEngineGuiOptionTooltipFrame()
    {
        var bounds = GtpEngineGuiOptionTooltipBounds;
        FillRect(new Rectangle(bounds.X + 8, bounds.Y + 10, bounds.Width, bounds.Height), new Color(0, 0, 0, 150));
        FillRect(bounds, new Color(30, 36, 43, 252));
        DrawRect(bounds, 2, new Color(147, 244, 200));
    }

    private static string AbbreviateOptionValue(string value, int maximumCharacters) =>
        value.Length <= maximumCharacters ? value : value[..Math.Max(0, maximumCharacters - 3)] + "...";

    internal void DrawDynamicOptionText(string text, Rectangle bounds, Color color, float scale)
    {
        if (text.All(character => _font.Characters.Contains(character)))
        {
            DrawFittedText(text, bounds, color, scale);
            return;
        }

        if (!_dynamicOptionTextTextures.TryGetValue(text, out var texture))
        {
            var png = _textRasterizer.RasterizePng(text, pixelHeight: 28, bold: true);
            using var stream = new MemoryStream(png, writable: false);
            texture = Texture2D.FromStream(_graphicsDevice, stream);
            _dynamicOptionTextTextures[text] = texture;
        }

        var targetHeight = MathF.Min(bounds.Height, _font.LineSpacing * scale);
        var fittedScale = MathF.Min(bounds.Width / (float)texture.Width, targetHeight / texture.Height);
        _spriteBatch.Draw(texture, new Rectangle(bounds.X, bounds.Y + (bounds.Height - (int)(texture.Height * fittedScale)) / 2, (int)(texture.Width * fittedScale), (int)(texture.Height * fittedScale)), color);
    }

    private void DrawGtpEngineRandomMoveSelectionDialog(GoAppSession session, Point mousePoint)
    {
        if (!session.IsGtpEngineRandomMoveSelectionDialogOpen) return;

        FillRect(new Rectangle(0, 0, _drawingContext.ScreenWidth, _drawingContext.ScreenHeight), new Color(0, 0, 0, 105));
        FillRect(new Rectangle(GtpEngineRandomMoveSelectionDialogBounds.X + 14, GtpEngineRandomMoveSelectionDialogBounds.Y + 16, GtpEngineRandomMoveSelectionDialogBounds.Width, GtpEngineRandomMoveSelectionDialogBounds.Height), new Color(0, 0, 0, 150));
        FillRect(GtpEngineRandomMoveSelectionDialogBounds, new Color(24, 29, 36, 252));
        DrawRect(GtpEngineRandomMoveSelectionDialogBounds, 2, new Color(116, 145, 146));
        DrawText("SELECT ITEM", new Vector2(GtpEngineRandomMoveSelectionDialogBounds.X + 30, GtpEngineRandomMoveSelectionDialogBounds.Y + 24), new Color(244, 238, 218), 0.68f);
        DrawDynamicOptionText(session.ActiveGtpEngineComboOption?.Label ?? "OPTION", new Rectangle(GtpEngineRandomMoveSelectionDialogBounds.X + 48, GtpEngineRandomMoveSelectionDialogBounds.Y + 76, GtpEngineRandomMoveSelectionDialogBounds.Width - 96, 28), new Color(180, 195, 195), 0.4f);

        var choices = session.GetActiveGtpEngineComboChoices();
        var startIndex = session.GtpEngineRandomMoveSelectionPageIndex * GoAppSession.GtpEngineComboSelectionPageSize;
        for (var slot = 0; slot < GoAppSession.GtpEngineComboSelectionPageSize; slot++)
        {
            var index = startIndex + slot;
            if (index >= choices.Count) break;
            var choice = choices[index];
            var bounds = GtpEngineRandomMoveSelectionDialogItemBounds(slot);
            var selected = index == session.GtpEngineRandomMoveSelectionIndex;
            var hovered = choice.IsEnabled && bounds.Contains(mousePoint);
            FillRect(bounds, selected ? new Color(38, 103, 86) : hovered ? new Color(43, 52, 62) : choice.IsEnabled ? new Color(15, 20, 26) : new Color(31, 31, 33));
            DrawRect(bounds, 1, selected ? new Color(147, 244, 200) : choice.IsEnabled ? new Color(67, 84, 92) : new Color(75, 63, 65));
            DrawDynamicOptionText(choice.Value, new Rectangle(bounds.X + 24, bounds.Y + 7, bounds.Width - 48, 32), choice.IsEnabled ? Color.White : new Color(145, 145, 145), 0.46f);
            if (!choice.IsEnabled)
                DrawDynamicOptionText(choice.DisabledReason, new Rectangle(bounds.X + 24, bounds.Y + 42, bounds.Width - 48, 24), new Color(255, 145, 151), 0.25f);
        }

        DrawPager(
            session.GtpEngineRandomMoveSelectionPageIndex,
            session.GetGtpEngineRandomMoveSelectionPageCount(),
            GtpEngineRandomMoveSelectionPreviousPageButtonBounds,
            GtpEngineRandomMoveSelectionNextPageButtonBounds,
            GtpEngineRandomMoveSelectionPageLabelBounds,
            mousePoint);

        DrawButton(GtpEngineRandomMoveSelectionDialogCancelButtonBounds, "CANCEL", false, mousePoint, scale: 0.38f);
        var canSelect = session.GtpEngineRandomMoveSelectionIndex >= 0 && session.GtpEngineRandomMoveSelectionIndex < choices.Count && choices[session.GtpEngineRandomMoveSelectionIndex].IsEnabled;
        DrawButton(GtpEngineRandomMoveSelectionDialogSelectButtonBounds, "SELECT", false, mousePoint, enabled: canSelect, scale: 0.36f);
    }

    private void DrawPager(int pageIndex, int pageCount, Rectangle previousBounds, Rectangle nextBounds, Rectangle labelBounds, Point mousePoint)
    {
        DrawButton(previousBounds, "PREV", false, mousePoint, enabled: pageIndex > 0, scale: 0.34f);
        DrawFittedText($"PAGE {pageIndex + 1} / {pageCount}", labelBounds, new Color(227, 224, 210), 0.38f);
        DrawButton(nextBounds, "NEXT", false, mousePoint, enabled: pageIndex < pageCount - 1, scale: 0.34f);
    }


    private void DrawGtpEngineDeleteConfirmation(GoAppSession session, Point mousePoint)
    {
        if (!session.IsGtpEngineDeleteConfirmationOpen)
        {
            return;
        }

        FillRect(new Rectangle(0, 0, _drawingContext.ScreenWidth, _drawingContext.ScreenHeight), new Color(0, 0, 0, 95));
        FillRect(new Rectangle(GtpEngineDeleteConfirmationBounds.X + 12, GtpEngineDeleteConfirmationBounds.Y + 14, GtpEngineDeleteConfirmationBounds.Width, GtpEngineDeleteConfirmationBounds.Height), new Color(0, 0, 0, 150));
        FillRect(GtpEngineDeleteConfirmationBounds, new Color(24, 29, 36, 252));
        DrawRect(GtpEngineDeleteConfirmationBounds, 2, new Color(255, 183, 146));

        DrawText("DELETE ENGINE", new Vector2(GtpEngineDeleteConfirmationBounds.X + 28, GtpEngineDeleteConfirmationBounds.Y + 24), new Color(255, 230, 160), 0.62f);
        DrawFittedText($"{session.GtpEngineDeleteConfirmationName} will be removed from the list.", new Rectangle(GtpEngineDeleteConfirmationBounds.X + 28, GtpEngineDeleteConfirmationBounds.Y + 92, GtpEngineDeleteConfirmationBounds.Width - 56, 42), Color.White, 0.5f);
        DrawText("DELETE?", new Vector2(GtpEngineDeleteConfirmationBounds.X + 28, GtpEngineDeleteConfirmationBounds.Y + 150), new Color(180, 195, 195), 0.46f);
        DrawButton(GtpEngineDeleteConfirmationCancelButtonBounds, "CANCEL", false, mousePoint, scale: 0.42f);
        DrawButton(GtpEngineDeleteConfirmationConfirmButtonBounds, "DELETE", false, mousePoint, scale: 0.42f);
    }


    private void DrawGtpEngineSelectionPathTooltips(GoAppSession session, Point mousePoint)
    {
        if (session.GetEngineSelector().PropertiesPage != 0) return;
        var selectedIndex = session.GtpEngineDialogSelectionIndex;
        if (selectedIndex < 0 || selectedIndex >= session.GtpEngineProfiles.Count) return;

        var profile = session.GtpEngineProfiles[selectedIndex];
        var executablePath = string.IsNullOrWhiteSpace(profile.ExecutablePath) ? "-" : profile.ExecutablePath;
        var displayWorkingDirectory = profile.WorkingDirectoryModel.DisplayValue;
        var executablePathRowBounds = EngineSelectorScreen.PropertyRow(1);
        var workingDirectoryRowBounds = EngineSelectorScreen.PropertyRow(2);

        // パス用ポップアップは一度に一つだけ表示する。二つのポップアップが重なると、
        // 後から描いた方が別行のホバー判定に見えてしまう。
        if (PopupFilePathTooltip.IsHovered(HeadUpDisplay.StickyNoteScreen, StickyNoteKind.GtpEnginePathHint, executablePathRowBounds, executablePath, mousePoint))
            HeadUpDisplay.PopupFilePathTooltip.Draw(
                HeadUpDisplay.StickyNoteScreen,
                StickyNoteKind.GtpEnginePathHint,
                executablePathRowBounds,
                executablePath,
                mousePoint,
                "EXE とは？",
                [
                    "思考エンジンの実行ファイルです。",
                    "いわゆる思考エンジンです。",
                    "通信方法の確認は、対局への",
                    "参加準備で行います。",
                ],
                _drawingContext,
                DrawDynamicOptionText);
        else if (PopupFilePathTooltip.IsHovered(HeadUpDisplay.StickyNoteScreen, StickyNoteKind.GtpEnginePathHint, workingDirectoryRowBounds, displayWorkingDirectory, mousePoint))
            HeadUpDisplay.PopupFilePathTooltip.Draw(
                HeadUpDisplay.StickyNoteScreen,
                StickyNoteKind.GtpEnginePathHint,
                workingDirectoryRowBounds,
                displayWorkingDirectory,
                mousePoint,
                "WORKDIR とは？",
                [
                    "この GUI ではなく、思考エンジンの",
                    "実行ファイルから見たカレント",
                    "ディレクトリーです。詳しくは",
                    "「ワーキングディレクトリー」で",
                    "調べてください。",
                ],
                _drawingContext,
                DrawDynamicOptionText);
    }


    public static bool GetLobbyEngineSettingsButtonHit(Point point) => LobbyEngineSettingsButtonBounds.Contains(point);
    private static Rectangle LobbyEngineSettingsButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Settings);

private static Rectangle GtpEngineSelectionDialogListBounds => new(270, 242, 650, 560);


private static Rectangle GtpEngineSelectionDialogCancelButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Cancel);


    private static Rectangle GtpEngineSelectionDialogOkButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Use);


    private static Rectangle GtpEngineSelectionDialogPreviousPageButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Previous);


    private static Rectangle GtpEngineSelectionDialogNextPageButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Next);


    private static Rectangle GtpEngineSelectionDialogAddButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Add);


    private static Rectangle GtpEngineSelectionDialogEditButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Edit);


    private static Rectangle GtpEngineSelectionDialogDuplicateButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Duplicate);


    private static Rectangle GtpEngineSelectionDialogDeleteButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Delete);

    private static Rectangle GtpEngineSelectionDialogOrderButtonBounds => EngineSelectorScreen.CommandBounds(EngineSelectorCommand.Order);


    private static Rectangle GtpEngineDeleteConfirmationBounds => new(654, 358, 612, 260);


    private static Rectangle GtpEngineDeleteConfirmationCancelButtonBounds => new(GtpEngineDeleteConfirmationBounds.X + 298, GtpEngineDeleteConfirmationBounds.Bottom - 76, 130, 48);


    private static Rectangle GtpEngineDeleteConfirmationConfirmButtonBounds => new(GtpEngineDeleteConfirmationBounds.X + 448, GtpEngineDeleteConfirmationBounds.Bottom - 76, 130, 48);


    private static Rectangle GtpEngineEditPanelBounds => EngineSelectorScreen.EditorBounds;


    private static Rectangle GtpEngineEditPanelCloseButtonBounds => EngineSelectorScreen.EditorDiscardBounds;


    private static Rectangle GtpEngineEditPanelSaveButtonBounds => EngineSelectorScreen.EditorSaveBounds;


    private static Rectangle GtpEngineEditPanelFileBrowseButtonBounds => new(
        GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField.ExecutablePath).X,
        GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField.ExecutablePath).Y,
        GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField.ExecutablePath).Width,
        GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField.ExecutablePath).Height);


    private static Rectangle GtpEngineEditPanelWorkingDirectoryBrowseButtonBounds => new(
        GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField.WorkingDirectory).X,
        GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField.WorkingDirectory).Y,
        GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField.WorkingDirectory).Width,
        GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField.WorkingDirectory).Height);


    private static Rectangle GtpEngineEditPanelGuiOptionsButtonBounds => new(AddPanelControlX, 590, 300, 56);


    private static Rectangle GtpEngineEditPanelInitialPositionRowBounds => new(AddPanelControlX, 654, 668, 56);


    private static Rectangle GtpEngineEditPanelInitialPositionProfileButtonBounds => new(AddPanelControlX + 152, 662, 220, 40);


    private static Rectangle GtpEngineEditPanelInitialPositionMethodButtonBounds => new(AddPanelControlX + 384, 662, 268, 40);


    private static Rectangle GtpEngineEditPanelLogRowBounds => new(AddPanelControlX, 718, 668, 56);


    private static Rectangle GtpEngineEditPanelLogButtonBounds => new(GtpEngineEditPanelLogRowBounds.X + 152, GtpEngineEditPanelLogRowBounds.Y + 8, 120, 40);


    private static Rectangle GtpEngineGuiOptionsDialogBounds => new(570, 180, 780, 700);


    private static Rectangle GtpEngineGuiOptionRowBounds(int slot) => new(GtpEngineGuiOptionsDialogBounds.X + 56, GtpEngineGuiOptionsDialogBounds.Y + 150 + slot * 68, GtpEngineGuiOptionsDialogBounds.Width - 112, 60);
    private static Rectangle GtpEngineGuiOptionValueBounds(int slot) => new(GtpEngineGuiOptionRowBounds(slot).X + 166, GtpEngineGuiOptionRowBounds(slot).Y + 8, 252, 44);
    private static Rectangle GtpEngineGuiOptionSpinValueBounds(int slot) => new(GtpEngineGuiOptionRowBounds(slot).X + 166, GtpEngineGuiOptionRowBounds(slot).Y + 8, 112, 44);
    private static Rectangle GtpEngineGuiOptionRangeBounds(int slot) => new(GtpEngineGuiOptionRowBounds(slot).X + 294, GtpEngineGuiOptionRowBounds(slot).Y + 12, 126, 36);
    private static Rectangle GtpEngineGuiOptionTooltipBounds => new(GtpEngineGuiOptionsDialogBounds.X + 40, GtpEngineGuiOptionsDialogBounds.Y + 520, GtpEngineGuiOptionsDialogBounds.Width - 80, 100);
    private static Rectangle GtpEngineGuiOptionDefaultButtonBounds(int slot) => new(GtpEngineGuiOptionRowBounds(slot).Right - 94, GtpEngineGuiOptionRowBounds(slot).Y + 10, 82, 40);
    private static Rectangle GtpEngineGuiOptionPrimaryButtonBounds(int slot) => new(GtpEngineGuiOptionRowBounds(slot).Right - 220, GtpEngineGuiOptionRowBounds(slot).Y + 10, 54, 40);
    private static Rectangle GtpEngineGuiOptionSecondaryButtonBounds(int slot) => new(GtpEngineGuiOptionRowBounds(slot).Right - 160, GtpEngineGuiOptionRowBounds(slot).Y + 10, 54, 40);
    private static Rectangle GtpEngineGuiOptionWideButtonBounds(int slot) => new(GtpEngineGuiOptionRowBounds(slot).Right - 220, GtpEngineGuiOptionRowBounds(slot).Y + 10, 114, 40);

    private static Rectangle GtpEngineGuiOptionsPreviousPageButtonBounds => new(GtpEngineGuiOptionsDialogBounds.X + 410, GtpEngineGuiOptionsDialogBounds.Y + 450, 100, 44);

    private static Rectangle GtpEngineGuiOptionsPageLabelBounds => new(GtpEngineGuiOptionsDialogBounds.X + 218, GtpEngineGuiOptionsDialogBounds.Y + 456, 180, 32);

    private static Rectangle GtpEngineGuiOptionsNextPageButtonBounds => new(GtpEngineGuiOptionsDialogBounds.X + 520, GtpEngineGuiOptionsDialogBounds.Y + 450, 100, 44);


    private static Rectangle GtpEngineGuiOptionsDialogCancelButtonBounds => new(GtpEngineGuiOptionsDialogBounds.Right - 330, GtpEngineGuiOptionsDialogBounds.Y + 20, 140, 52);


    private static Rectangle GtpEngineGuiOptionsDialogOkButtonBounds => new(GtpEngineGuiOptionsDialogBounds.Right - 170, GtpEngineGuiOptionsDialogBounds.Y + 20, 140, 52);

    private static Rectangle GtpEngineRandomMoveSelectionDialogBounds => new(610, 238, 700, 588);

    private static Rectangle GtpEngineRandomMoveSelectionDialogItemBounds(int index) =>
        new(GtpEngineRandomMoveSelectionDialogBounds.X + 48, GtpEngineRandomMoveSelectionDialogBounds.Y + 112 + index * 76, GtpEngineRandomMoveSelectionDialogBounds.Width - 96, 60);

    private static Rectangle GtpEngineRandomMoveSelectionPreviousPageButtonBounds => new(GtpEngineRandomMoveSelectionDialogBounds.X + 340, GtpEngineRandomMoveSelectionDialogBounds.Y + 430, 100, 44);

    private static Rectangle GtpEngineRandomMoveSelectionPageLabelBounds => new(GtpEngineRandomMoveSelectionDialogBounds.X + 148, GtpEngineRandomMoveSelectionDialogBounds.Y + 436, 180, 32);

    private static Rectangle GtpEngineRandomMoveSelectionNextPageButtonBounds => new(GtpEngineRandomMoveSelectionDialogBounds.X + 450, GtpEngineRandomMoveSelectionDialogBounds.Y + 430, 100, 44);

    private static Rectangle GtpEngineRandomMoveSelectionDialogCancelButtonBounds => new(GtpEngineRandomMoveSelectionDialogBounds.Right - 330, GtpEngineRandomMoveSelectionDialogBounds.Y + 20, 140, 52);

    private static Rectangle GtpEngineRandomMoveSelectionDialogSelectButtonBounds => new(GtpEngineRandomMoveSelectionDialogBounds.Right - 170, GtpEngineRandomMoveSelectionDialogBounds.Y + 20, 140, 52);


    private static readonly GtpEngineProfileEditField[] GtpEngineEditableTextFields =
    {
        GtpEngineProfileEditField.DisplayName,
        GtpEngineProfileEditField.Arguments,
    };


    private static Rectangle GtpEngineEditPanelFieldRowBounds(GtpEngineProfileEditField field) => field switch
    {
        GtpEngineProfileEditField.DisplayName => new Rectangle(AddPanelControlX, 272, 668, 48),
        GtpEngineProfileEditField.DefaultCgosLoginName => new Rectangle(AddPanelControlX, 304, 668, 48),
        GtpEngineProfileEditField.DefaultCgosPlainTextPassword => new Rectangle(AddPanelControlX, 360, 668, 48),
        GtpEngineProfileEditField.ExecutablePath => new Rectangle(AddPanelControlX, 352, 668, 48),
        GtpEngineProfileEditField.WorkingDirectory => new Rectangle(AddPanelControlX, 432, 668, 48),
        GtpEngineProfileEditField.Arguments => new Rectangle(AddPanelControlX, 512, 668, 48),
        _ => Rectangle.Empty,
    };


    private static Rectangle GtpEngineEditPanelFieldTextBounds(GtpEngineProfileEditField field)
    {
        var index = EngineSelectorForms.Registration.Fields.ToList().FindIndex(item => item.Id == field.ToString());
        if (index >= 0) return EngineSelectorScreen.EditorField(index).Value;
        var bounds = GtpEngineEditPanelFieldRowBounds(field);
        return new Rectangle(bounds.X + 152, bounds.Y + 7, bounds.Width - 168, 42);
    }


private static Rectangle GtpEngineSelectionDialogPropertyRowBounds(int index) => EngineSelectorScreen.PropertyRow(index);


    private void FillRect(Rectangle bounds, Color color) => _drawingContext.FillRectangle(bounds, color);
    private void DrawRect(Rectangle bounds, int thickness, Color color) => _drawingContext.DrawRectangle(bounds, thickness, color);
    private void DrawLine(Vector2 start, Vector2 end, float thickness, Color color) => _drawingContext.DrawLine(start, end, thickness, color);
    private void DrawCircle(Vector2 center, float radius, Color color) => _drawingContext.DrawCircle(center, radius, color);
    private void DrawText(string text, Vector2 position, Color color, float scale) => _drawingContext.DrawText(text, position, color, scale);
    private void DrawFittedText(string text, Rectangle bounds, Color color, float scale) => _drawingContext.DrawFittedText(text, bounds, color, scale);
    private void DrawButton(Rectangle bounds, string label, bool selected, Point mousePoint, bool enabled = true, float scale = 0.5f) =>
        _drawingContext.DrawButton(bounds, label, selected, mousePoint, enabled, scale);
    private void DrawDataRowFrame(Rectangle bounds) => _drawingContext.DrawDataRowFrame(bounds);
    private void DrawUiLabel(UiLabel label) => DrawFittedText(label.Text, label.Bounds, UiLabel.TextColor, label.Scale);
    private void DrawTextBoxSelection(string text, int start, int length, Rectangle bounds, float scale) => _drawingContext.DrawTextSelection(text, start, length, bounds, scale);
    private void DrawTextBoxCaret(string text, int caret, Rectangle bounds, float scale) => _drawingContext.DrawTextCaret(text, caret, bounds, scale);
    private void DrawRoundedFill(Rectangle bounds, int radius, Color color) => _drawingContext.FillRoundedRectangle(bounds, radius, color);
    private void DrawPlayerRoleFaceIcon(Vector2 center, bool isComputer) => _drawingContext.DrawPlayerRoleFaceIcon(center, isComputer);
    private void DrawPathPropertyRow(Rectangle bounds, string label, string value)
    {
        DrawDataRowFrame(bounds);
        DrawUiLabel(UiLabel.InCompactRow(label, bounds));
        DrawFittedText(value, new Rectangle(bounds.X + 152, bounds.Y + 7, bounds.Width - 168, 38), Color.White, 0.46f);
    }
    private void DrawEditableTextEditHint(bool editing, bool hovered, Rectangle bounds)
    {
        if (editing || !hovered) { _editActionBadge.Hide(); return; }
        _editActionBadge.SetAnchorBounds(bounds);
        _editActionBadge.Show();
        _editActionBadge.Draw(_drawingContext);
    }
    private void DrawTabNavigationHint(Rectangle bounds, int tabIndex, int activeIndex, int stopCount)
    {
        if (activeIndex < 0 || tabIndex == activeIndex || stopCount < 2) return;
        var previous = tabIndex == (activeIndex + stopCount - 1) % stopCount;
        var next = tabIndex == (activeIndex + 1) % stopCount;
        if (!previous && !next) return;
        var text = previous ? "SHIFT + TAB" : "TAB";
        var width = previous ? 132 : 56;
        var hint = new Rectangle(bounds.X - width - 6, bounds.Y - 34, width, 28);
        DrawRoundedFill(hint, 6, new Color(4, 6, 8, 235));
        DrawFittedText(text, new Rectangle(hint.X + 4, hint.Y + 2, hint.Width - 8, hint.Height - 4), Color.White, 0.32f);
    }

}
