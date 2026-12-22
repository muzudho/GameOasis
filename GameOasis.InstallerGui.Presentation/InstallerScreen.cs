namespace KifuwarabeGo2026.InstallerGui.Presentation;

using KifuwarabeGo2026.InstallerEngine;
using StationeryUI.MonoGame;
using StationeryButton = StationeryUI.MonoGame.Controls.Button.Button;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StationeryUI.MonoGame.Controls;

public sealed class InstallerScreen : IDisposable
{
    private const int VersionsPerPage = 8;
    private readonly IInstallerGuiPlatform _platform;
    private readonly IInstallerEngine _engine;
    private readonly KfwStationeryDrawingTools _draw;
    private readonly Action _exitApplication;
    private readonly object _stateGate = new();
    private readonly StationeryButton _start = new(new Rectangle(560, 280, 210, 66), "START LOBBY", 0.28f);
    private readonly StationeryButton _shortcut = new(new Rectangle(480, 785, 650, 66), "CREATE LOBBY DESKTOP SHORTCUT", 0.27f);
    private readonly StationeryButton _guiUpdate = new(new Rectangle(800, 280, 250, 66), "GUI UPDATE", 0.34f);
    private readonly StationeryButton _engineFolder = new(new Rectangle(560, 390, 210, 66), "OPEN FOLDER", 0.30f);
    private readonly StationeryButton _engineUpdate = new(new Rectangle(800, 390, 250, 66), "ENGINE UPDATE", 0.30f);
    private readonly StationeryButton _allUpdate = new(new Rectangle(960, 570, 480, 66), "CHECK GUI + ENGINE UPDATES", 0.27f);
    private readonly StationeryButton _versionsButton = new(new Rectangle(480, 570, 430, 66), "MANAGE INSTALLED VERSIONS", 0.27f);
    private readonly StationeryButton _back = new(new Rectangle(1310, 205, 170, 58), "BACK", 0.34f);
    private readonly StationeryButton _previousPage = new(new Rectangle(560, 815, 220, 52), "PREVIOUS", 0.27f);
    private readonly StationeryButton _nextPage = new(new Rectangle(1140, 815, 220, 52), "NEXT", 0.30f);
    private readonly StationeryButton _open = new(new Rectangle(850, 895, 220, 58), "OPEN FOLDER", 0.28f);
    private readonly StationeryButton _remove = new(new Rectangle(1100, 895, 300, 58), "UNINSTALL", 0.32f);
    private readonly StationeryButton _confirm = new(new Rectangle(1010, 700, 210, 58), "UNINSTALL", 0.28f);
    private readonly StationeryButton _cancel = new(new Rectangle(760, 700, 210, 58), "CANCEL", 0.34f);
    private readonly GearButton _settingsButton = new(new Rectangle(1740, 920, 90, 72));
    private readonly StationeryButton _settingsBack = new(new Rectangle(1310, 205, 170, 58), "BACK", 0.34f);
    private readonly StationeryButton _browseInstall = new(new Rectangle(1260, 315, 240, 62), "BROWSE", 0.34f);
    private readonly StationeryButton _defaultInstall = new(new Rectangle(990, 315, 240, 62), "AUTOMATIC", 0.29f);
    private readonly StationeryButton _openInstall = new(new Rectangle(720, 315, 240, 62), "OPEN FOLDER", 0.25f);
    private readonly StationeryButton _browseScreenshots = new(new Rectangle(1260, 500, 240, 62), "BROWSE", 0.34f);
    private readonly StationeryButton _openScreenshots = new(new Rectangle(990, 500, 240, 62), "OPEN FOLDER", 0.25f);
    private readonly StationeryButton _openSettingsFile = new(new Rectangle(1260, 685, 240, 62), "OPEN FILE", 0.32f);
    private MouseState _previousMouse;
    private KeyboardState _previousKeyboard;
    private GamePadState _previousGamePad;
    private bool _versionsPage;
    private bool _settingsPage;
    private bool _confirming;
    private bool _busy;
    private bool _loadingVersions;
    private float _spinnerAngle;
    private string _status = "READY";
    private string? _shownCommunicationWarning;
    private IReadOnlyList<InstalledVersion> _installed = [];
    private readonly HashSet<string> _markedForRemoval = new(StringComparer.OrdinalIgnoreCase);
    private int _selectedIndex;
    private int _firstVisible;

    public InstallerScreen(KfwStationeryDrawingTools drawingTools, IInstallerGuiPlatform platform, IInstallerEngine engine, Action exitApplication)
    {
        _draw = drawingTools;
        _exitApplication = exitApplication;
        _platform = platform;
        _engine = engine;
    }

    public void Update()
    {
        if (_engine is IInstallerEngineCommunicationStatus communication &&
            communication.CommunicationWarning is { } warning &&
            !string.Equals(warning, _shownCommunicationWarning, StringComparison.Ordinal))
        {
            _shownCommunicationWarning = warning;
            SetStatus("ENGINE COMMUNICATION FAILED; USING IN-PROCESS FALLBACK: " + warning);
        }
        if (_loadingVersions) _spinnerAngle = (_spinnerAngle + 0.11f) % MathHelper.TwoPi;
        var mouse = Mouse.GetState();
        var keyboard = Keyboard.GetState();
        var gamePad = GamePad.GetState(PlayerIndex.One);
        var point = _draw.ToVirtualPoint(mouse.Position);
        var click = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
        if (_confirming) UpdateConfirmation(point, click, keyboard, gamePad);
        else if (_settingsPage) UpdateSettings(point, click, keyboard, gamePad);
        else if (_versionsPage) UpdateVersions(point, click, keyboard, gamePad);
        else UpdateMain(point, click, keyboard, gamePad);
        _previousMouse = mouse;
        _previousKeyboard = keyboard;
        _previousGamePad = gamePad;
    }

    public void Draw()
    {
        var mouse = _draw.ToVirtualPoint(Mouse.GetState().Position);
        _draw.Begin();
        _draw.DrawBackground();
        _draw.DrawText("INSTALLER", new Vector2(120, 102), new Color(244, 238, 218), 0.74f);
        _draw.DrawGameOasisLogo(new Rectangle(1380, 80, 450, 72));
        if (_settingsPage) DrawSettings(mouse); else if (_versionsPage) DrawVersions(mouse); else DrawMain(mouse);
        DrawStatus();
        if (_confirming) DrawConfirmation(mouse);
        DrawBreadcrumb();
        _draw.End();
    }

    private void DrawBreadcrumb()
    {
        var path = _settingsPage
            ? "INSTALLER  >  SETTINGS"
            : _versionsPage
                ? "INSTALLER  >  VERSIONS"
                : "INSTALLER";
        _draw.FillRectangle(new Rectangle(24, 1036, 430, 36), new Color(0, 0, 0, 160));
        _draw.DrawFittedText(path, new Rectangle(38, 1041, 402, 26), new Color(225, 240, 232), 0.40f);
    }

    private void DrawMain(Point mouse)
    {
        var state = _engine.GetState();
        DrawProductRow("GUI", state.GuiCurrentVersion, 280);
        DrawProductRow("ENGINE", state.EngineCurrentVersion, 390);
        _draw.DrawText("COMMON OPERATIONS", new Vector2(480, 510), new Color(99, 223, 185), 0.38f);
        SetButtonsEnabled(!_busy, _start, _guiUpdate, _engineFolder, _engineUpdate, _allUpdate, _versionsButton);
        _start.Draw(mouse, _draw); _guiUpdate.Draw(mouse, _draw); _engineFolder.Draw(mouse, _draw);
        _engineUpdate.Draw(mouse, _draw); _allUpdate.Draw(mouse, _draw); _versionsButton.Draw(mouse, _draw);
        SetButtonsEnabled(!_busy, _shortcut);
        _shortcut.Draw(mouse, _draw);
        _draw.DrawFittedText("S: START LOBBY   G: GUI UPDATE   E: ENGINE UPDATE   A: ALL   I: VERSIONS",
            new Rectangle(480, 665, 980, 55), new Color(150, 171, 178), 0.56f);
        _draw.DrawFittedText("CTRL + P: SCREENSHOT (SHARED APPLICATION SETTING)",
            new Rectangle(480, 720, 980, 55), new Color(150, 171, 178), 0.52f);
        _settingsButton.Draw(_draw, mouse);
    }

    private void DrawSettings(Point mouse)
    {
        var state = _engine.GetState();
        _draw.DrawText("APPLICATION SETTINGS", new Vector2(120, 220), Color.White, 0.62f);
        _draw.DrawText("INSTALLATION FOLDER", new Vector2(180, 275), new Color(99, 223, 185), 0.42f);
        _draw.DrawDataRowFrame(new Rectangle(160, 305, 1360, 82));
        _draw.DrawFittedText(state.InstallationRoot,
            new Rectangle(190, 323, 500, 46), Color.White, 0.38f);
        _openInstall.Draw(mouse, _draw); _defaultInstall.Draw(mouse, _draw); _browseInstall.Draw(mouse, _draw);
        _draw.DrawText("SCREENSHOT FOLDER", new Vector2(180, 460), new Color(99, 223, 185), 0.42f);
        _draw.DrawDataRowFrame(new Rectangle(160, 490, 1360, 82));
        _draw.DrawFittedText(state.ScreenshotSaveDirectory,
            new Rectangle(190, 508, 770, 46), Color.White, 0.42f);
        _openScreenshots.Draw(mouse, _draw); _browseScreenshots.Draw(mouse, _draw);
        _draw.DrawText("SHARED SETTINGS FILE", new Vector2(180, 645), new Color(99, 223, 185), 0.42f);
        _draw.DrawDataRowFrame(new Rectangle(160, 675, 1360, 82));
        _draw.DrawFittedText(state.SharedSettingsFile,
            new Rectangle(190, 693, 1040, 46), Color.White, 0.40f);
        _openSettingsFile.Draw(mouse, _draw);
        var closeBounds = new Rectangle(180, 800, 36, 36);
        DrawCheckbox(closeBounds, state.CloseAfterStartingGui, enabled: true);
        _draw.DrawFittedText("CLOSE INSTALLER AFTER STARTING GUI",
            new Rectangle(240, 788, 780, 60), Color.White, 0.54f);
        _settingsBack.Draw(mouse, _draw);
        _draw.DrawFittedText("THIS SETTING IS SHARED BY THE INSTALLER AND EVERY GUI VERSION.",
            new Rectangle(380, 890, 1120, 60), new Color(150, 171, 178), 0.38f);
    }

    private void DrawProductRow(string product, string? version, int y)
    {
        var rowBounds = new Rectangle(120, y - 8, 1360, 82);
        _draw.DrawDataRowFrame(rowBounds);
        if (product == "GUI") DrawBoardIcon(new Rectangle(150, y + 2, 54, 54));
        else DrawRobotIcon(new Rectangle(150, y + 2, 54, 54));
        _draw.DrawFittedText(product, new Rectangle(230, rowBounds.Y, 145, rowBounds.Height), Color.White, 0.48f);
        _draw.DrawFittedText(string.IsNullOrWhiteSpace(version) ? "NOT INSTALLED" : "v" + version.TrimStart('v', 'V'),
            new Rectangle(400, rowBounds.Y, 140, rowBounds.Height), new Color(178, 219, 226), 0.44f);
    }

    private void DrawBoardIcon(Rectangle bounds)
    {
        var color = new Color(178, 219, 226);
        _draw.DrawRectangle(bounds, 3, color);
        for (var index = 1; index < 4; index++)
        {
            var offset = index * bounds.Width / 4;
            _draw.DrawLine(new Vector2(bounds.X + offset, bounds.Y + 5), new Vector2(bounds.X + offset, bounds.Bottom - 5), 2, color);
            _draw.DrawLine(new Vector2(bounds.X + 5, bounds.Y + offset), new Vector2(bounds.Right - 5, bounds.Y + offset), 2, color);
        }
        _draw.DrawCircle(new Vector2(bounds.Center.X, bounds.Center.Y), 6, new Color(99, 223, 185));
    }

    private void DrawRobotIcon(Rectangle bounds)
    {
        var color = new Color(178, 219, 226);
        var face = new Rectangle(bounds.X + 3, bounds.Y + 11, bounds.Width - 6, bounds.Height - 14);
        _draw.DrawRectangle(face, 3, color);
        _draw.DrawLine(new Vector2(bounds.Center.X, bounds.Y + 11), new Vector2(bounds.Center.X, bounds.Y + 2), 3, color);
        _draw.DrawCircle(new Vector2(bounds.Center.X, bounds.Y + 2), 4, new Color(99, 223, 185));
        _draw.DrawCircle(new Vector2(face.X + 14, face.Y + 15), 5, color);
        _draw.DrawCircle(new Vector2(face.Right - 14, face.Y + 15), 5, color);
        _draw.DrawLine(new Vector2(face.X + 14, face.Bottom - 10), new Vector2(face.Right - 14, face.Bottom - 10), 3, color);
    }

    private void DrawCheckbox(Rectangle bounds, bool isChecked, bool enabled)
    {
        var color = enabled ? new Color(178, 219, 226) : new Color(92, 112, 118);
        _draw.DrawRectangle(bounds, 3, color);
        if (!isChecked) return;
        var checkColor = new Color(99, 223, 185);
        _draw.DrawLine(new Vector2(bounds.X + 6, bounds.Y + 16), new Vector2(bounds.X + 13, bounds.Bottom - 6), 4, checkColor);
        _draw.DrawLine(new Vector2(bounds.X + 13, bounds.Bottom - 6), new Vector2(bounds.Right - 5, bounds.Y + 6), 4, checkColor);
    }

    private void DrawVersions(Point mouse)
    {
        _draw.DrawText("INSTALLED VERSIONS", new Vector2(120, 220), Color.White, 0.56f);
        for (var row = 0; row < VersionsPerPage; row++)
        {
            var index = _firstVisible + row;
            if (index >= _installed.Count) break;
            var item = _installed[index];
            var bounds = new Rectangle(120, 290 + row * 65, 1360, 56);
            var marked = _markedForRemoval.Contains(Identity(item));
            _draw.DrawDataRowFrame(bounds, active: index == _selectedIndex || marked, hovered: bounds.Contains(mouse));
            DrawCheckbox(new Rectangle(145, bounds.Y + 13, 30, 30), marked, item.CanUninstall);
            if (item.Product == InstalledProduct.Engine) DrawRobotIcon(new Rectangle(190, bounds.Y + 9, 38, 38));
            else DrawBoardIcon(new Rectangle(190, bounds.Y + 9, 38, 38));
            _draw.DrawFittedText(item.ProductName, new Rectangle(245, bounds.Y + 4, 150, 48), Color.White, 0.64f);
            _draw.DrawFittedText(item.Version, new Rectangle(410, bounds.Y + 4, 160, 48), new Color(178, 219, 226), 0.64f);
            _draw.DrawFittedText(FormatSize(item.SizeInBytes), new Rectangle(590, bounds.Y + 4, 140, 48), Color.White, 0.60f);
            _draw.DrawFittedText(string.IsNullOrEmpty(item.Protection) ? "AVAILABLE" : item.Protection,
                new Rectangle(750, bounds.Y + 4, 210, 48), item.CanUninstall ? new Color(151, 255, 215) : new Color(255, 190, 150), 0.54f);
            _draw.DrawFittedText(item.DirectoryPath, new Rectangle(980, bounds.Y + 8, 470, 40), new Color(150, 171, 178), 0.24f);
        }
        var pageCount = Math.Max(1, (_installed.Count + VersionsPerPage - 1) / VersionsPerPage);
        var currentPage = Math.Min(pageCount, _firstVisible / VersionsPerPage + 1);
        var firstItem = _installed.Count == 0 ? 0 : _firstVisible + 1;
        var lastItem = Math.Min(_firstVisible + VersionsPerPage, _installed.Count);
        _previousPage.IsEnabled = !_loadingVersions && _firstVisible > 0;
        _nextPage.IsEnabled = !_loadingVersions && _firstVisible + VersionsPerPage < _installed.Count;
        _previousPage.Draw(mouse, _draw);
        _nextPage.Draw(mouse, _draw);
        _draw.DrawFittedText($"PAGE {currentPage} / {pageCount}    {firstItem}-{lastItem} OF {_installed.Count}",
            new Rectangle(800, 815, 320, 52), new Color(178, 219, 226), 0.48f);
        _back.Draw(mouse, _draw); _open.Draw(mouse, _draw);
        _remove.IsEnabled = RemovalTargets.Count > 0 && !_busy;
        _remove.Draw(mouse, _draw);
        _draw.DrawFittedText("CLICK/SPACE: MARK   UP/DOWN: MOVE   LEFT/RIGHT: PAGE   O: OPEN   DELETE: UNINSTALL   ESC: BACK",
            new Rectangle(120, 855, 1360, 36), new Color(150, 171, 178), 0.42f);
        if (_loadingVersions) DrawLoadingSpinner();
    }

    private void DrawLoadingSpinner()
    {
        _draw.FillRectangle(new Rectangle(650, 430, 620, 220), new Color(12, 18, 23, 235));
        _draw.DrawRectangle(new Rectangle(650, 430, 620, 220), 2, new Color(82, 111, 114));
        var center = new Vector2(960, 510);
        for (var index = 0; index < 12; index++)
        {
            var angle = _spinnerAngle + MathHelper.TwoPi * index / 12f;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var color = index < 4 ? new Color(99, 223, 185) : index < 8 ? new Color(178, 219, 226) : new Color(68, 91, 98);
            _draw.DrawLine(center + direction * 28, center + direction * 58, 7, color);
        }
        _draw.DrawFittedText("SCANNING INSTALLED VERSIONS...", new Rectangle(720, 585, 480, 42), Color.White, 0.46f);
    }

    private void DrawStatus()
    {
        string text; lock (_stateGate) text = _status;
        _draw.FillRectangle(new Rectangle(0, 960, 1920, 60), new Color(12, 18, 23, 235));
        _draw.DrawFittedText(text, new Rectangle(120, 962, 1680, 54), _busy ? new Color(255, 225, 128) : new Color(151, 255, 215), 0.60f);
    }

    private void DrawConfirmation(Point mouse)
    {
        _draw.FillRectangle(new Rectangle(0, 0, 1920, 1080), new Color(0, 0, 0, 170));
        var bounds = new Rectangle(570, 390, 780, 400);
        _draw.FillRectangle(bounds, new Color(21, 25, 32, 252)); _draw.DrawRectangle(bounds, 2, new Color(255, 145, 151));
        _draw.DrawText("UNINSTALL VERSION?", new Vector2(620, 440), new Color(244, 238, 218), 0.54f);
        var targets = RemovalTargets;
        var size = targets.Sum(item => item.SizeInBytes);
        _draw.DrawFittedText(targets.Count == 0 ? "NO VERSION" : $"{targets.Count} VERSION(S)  {FormatSize(size)} WILL BE RELEASED",
            new Rectangle(640, 535, 640, 70), Color.White, 0.38f);
        _draw.DrawFittedText("THIS CANNOT BE UNDONE.", new Rectangle(640, 615, 640, 40), new Color(255, 180, 170), 0.32f);
        _cancel.Draw(mouse, _draw); _confirm.Draw(mouse, _draw);
    }

    private void UpdateMain(Point point, bool click, KeyboardState keyboard, GamePadState gamePad)
    {
        if (_busy) return;
        if ((click && _start.IsHit(point)) || Pressed(keyboard, Keys.S)) StartGui();
        else if (click && _shortcut.IsHit(point))
        {
            try { SetStatus(_platform.CreateLobbyShortcut()); }
            catch (Exception exception) { SetStatus("SHORTCUT FAILED: " + exception.Message); }
        }
        else if ((click && _guiUpdate.IsHit(point)) || Pressed(keyboard, Keys.G)) _ = UpdateProductAsync(InstallerProduct.Gui);
        else if ((click && _engineUpdate.IsHit(point)) || Pressed(keyboard, Keys.E)) _ = UpdateProductAsync(InstallerProduct.Engine);
        else if ((click && _allUpdate.IsHit(point)) || Pressed(keyboard, Keys.A)) _ = UpdateAllAsync();
        else if ((click && _engineFolder.IsHit(point)) || Pressed(keyboard, Keys.O)) OpenCurrentEngine();
        else if ((click && _versionsButton.IsHit(point)) || Pressed(keyboard, Keys.I) || GamePadPressed(gamePad, Buttons.A)) { _versionsPage = true; _ = LoadVersionsAsync(); }
        else if (click && _settingsButton.IsHit(point)) _settingsPage = true;
    }

    private void UpdateSettings(Point point, bool click, KeyboardState keyboard, GamePadState gamePad)
    {
        if ((click && _settingsBack.IsHit(point)) || Pressed(keyboard, Keys.Escape) || GamePadPressed(gamePad, Buttons.B)) { _settingsPage = false; return; }
        if (click && _browseInstall.IsHit(point))
        {
            var selected = _platform.SelectFolder("Select the installation folder for Game Oasis.", _engine.GetState().InstallationRoot);
            if (selected is not null) ApplyInstallationDirectory(selected);
        }
        else if (click && _defaultInstall.IsHit(point)) ApplyInstallationDirectory(null);
        else if (click && _openInstall.IsHit(point))
            SetStatus(_platform.OpenFolder(_engine.GetState().InstallationRoot) ? "INSTALLATION FOLDER OPENED" : "INSTALLATION FOLDER COULD NOT BE OPENED");
        else if (click && _browseScreenshots.IsHit(point))
        {
            var selected = _platform.SelectFolder("Select the folder for screenshots.", _engine.GetState().ScreenshotSaveDirectory);
            if (selected is not null)
            {
                var result = _engine.ChangeScreenshotDirectory(selected);
                SetStatus(result.IsSuccess ? "SCREENSHOT FOLDER SAVED: " + selected : "SETTINGS SAVE FAILED: " + result.Message);
            }
        }
        else if (click && _openScreenshots.IsHit(point))
            SetStatus(_platform.OpenFolder(_engine.GetState().ScreenshotSaveDirectory) ? "SCREENSHOT FOLDER OPENED" : "SCREENSHOT FOLDER COULD NOT BE OPENED");
        else if (click && _openSettingsFile.IsHit(point))
            SetStatus(_platform.OpenFile(_engine.GetState().SharedSettingsFile) ? "SETTINGS FILE OPENED" : "SETTINGS FILE COULD NOT BE OPENED");
        else if (click && new Rectangle(170, 778, 870, 80).Contains(point))
        {
            var value = !_engine.GetState().CloseAfterStartingGui;
            var result = _engine.ChangeCloseAfterStartingGui(value);
            SetStatus(result.IsSuccess
                ? value ? "INSTALLER WILL CLOSE AFTER GUI START" : "INSTALLER WILL REMAIN OPEN AFTER GUI START"
                : "SETTINGS SAVE FAILED: " + result.Message);
        }
    }

    private void ApplyInstallationDirectory(string? directory)
    {
        var result = _engine.ChangeInstallationDirectory(directory);
        if (result.IsSuccess && result.Value is { } state)
        {
            RefreshVersions();
            SetStatus(string.IsNullOrWhiteSpace(directory)
                ? "AUTOMATIC INSTALLATION FOLDER CREATED: " + state.InstallationRoot
                : "INSTALLATION FOLDER SAVED: " + state.InstallationRoot);
        }
        else SetStatus("INSTALLATION FOLDER SAVE FAILED: " + result.Message);
    }

    private void UpdateVersions(Point point, bool click, KeyboardState keyboard, GamePadState gamePad)
    {
        if (_loadingVersions)
        {
            if ((click && _back.IsHit(point)) || Pressed(keyboard, Keys.Escape) || GamePadPressed(gamePad, Buttons.B)) _versionsPage = false;
            return;
        }
        for (var row = 0; row < VersionsPerPage; row++)
        {
            var index = _firstVisible + row;
            if (index < _installed.Count && click && new Rectangle(120, 290 + row * 65, 1360, 56).Contains(point))
            {
                Select(index);
                ToggleMark();
            }
        }
        if (Pressed(keyboard, Keys.Up) || GamePadPressed(gamePad, Buttons.DPadUp)) Select(_selectedIndex - 1);
        if (Pressed(keyboard, Keys.Down) || GamePadPressed(gamePad, Buttons.DPadDown)) Select(_selectedIndex + 1);
        if ((click && _previousPage.IsHit(point)) || Pressed(keyboard, Keys.PageUp) || Pressed(keyboard, Keys.Left) || GamePadPressed(gamePad, Buttons.DPadLeft)) NavigatePage(-1);
        if ((click && _nextPage.IsHit(point)) || Pressed(keyboard, Keys.PageDown) || Pressed(keyboard, Keys.Right) || GamePadPressed(gamePad, Buttons.DPadRight)) NavigatePage(1);
        if (Pressed(keyboard, Keys.Space) || GamePadPressed(gamePad, Buttons.A)) ToggleMark();
        if ((click && _back.IsHit(point)) || Pressed(keyboard, Keys.Escape) || GamePadPressed(gamePad, Buttons.B)) _versionsPage = false;
        else if ((click && _open.IsHit(point)) || Pressed(keyboard, Keys.O)) OpenSelected();
        else if ((click && _remove.IsHit(point)) || Pressed(keyboard, Keys.Delete)) { if (RemovalTargets.Count > 0) _confirming = true; }
    }

    private void UpdateConfirmation(Point point, bool click, KeyboardState keyboard, GamePadState gamePad)
    {
        if ((click && _cancel.IsHit(point)) || Pressed(keyboard, Keys.Escape) || GamePadPressed(gamePad, Buttons.B)) _confirming = false;
        else if ((click && _confirm.IsHit(point)) || Pressed(keyboard, Keys.Enter) || GamePadPressed(gamePad, Buttons.A))
        {
            var targets = RemovalTargets;
            _confirming = false;
            if (targets.Count == 0) return;
            var failures = new List<string>();
            foreach (var target in targets)
            {
                var result = _engine.Uninstall(target);
                if (!result.IsSuccess) failures.Add($"{target.ProductName} {target.Version}: {result.Message}");
            }
            _markedForRemoval.Clear();
            SetStatus(failures.Count == 0
                ? $"UNINSTALLED {targets.Count} VERSION(S), RELEASED {FormatSize(targets.Sum(item => item.SizeInBytes))}"
                : $"UNINSTALLED {targets.Count - failures.Count}; FAILED {failures.Count}: {failures[0]}");
            RefreshVersions();
        }
    }

    private async Task UpdateProductAsync(InstallerProduct product)
    {
        _busy = true;
        try
        {
            var progress = new InstallerProgressReporter(SetStatus);
            var result = await _engine.UpdateAsync(product, progress);
            SetStatus(result.IsSuccess ? result.Message : result.IsCanceled ? "UPDATE CANCELED" : "UPDATE FAILED: " + result.Message);
        }
        finally { _busy = false; RefreshVersions(); }
    }

    private async Task LoadVersionsAsync()
    {
        if (_loadingVersions) return;
        _busy = true;
        _loadingVersions = true;
        SetStatus("SCANNING INSTALLED VERSIONS...");
        try
        {
            var versions = await Task.Run(_engine.GetInstalledVersions);
            _installed = versions;
            _markedForRemoval.IntersectWith(_installed.Where(item => item.CanUninstall).Select(Identity));
            Select(Math.Min(_selectedIndex, _installed.Count - 1));
            SetStatus($"FOUND {_installed.Count} INSTALLED VERSION(S)");
        }
        catch (Exception exception) { SetStatus("VERSION SCAN FAILED: " + exception.Message); }
        finally { _loadingVersions = false; _busy = false; }
    }

    private async Task UpdateAllAsync() { await UpdateProductAsync(InstallerProduct.Gui); await UpdateProductAsync(InstallerProduct.Engine); }
    private void StartGui() { var result = _engine.StartGui(); SetStatus(result.Message); if (result.IsSuccess && _engine.GetState().CloseAfterStartingGui) _exitApplication(); }
    private void OpenCurrentEngine() { var directory = _engine.GetCurrentDirectory(InstallerProduct.Engine); SetStatus(directory is not null && _platform.OpenFolder(directory) ? "ENGINE FOLDER OPENED" : "ENGINE IS NOT INSTALLED"); }
    private void OpenSelected() { var item = Selected; if (item is not null) SetStatus(_platform.OpenFolder(item.DirectoryPath) ? "FOLDER OPENED" : "FOLDER COULD NOT BE OPENED"); }
    private void RefreshVersions() { _installed = _engine.GetInstalledVersions(); _markedForRemoval.IntersectWith(_installed.Where(item => item.CanUninstall).Select(Identity)); Select(Math.Min(_selectedIndex, _installed.Count - 1)); }
    private void ToggleMark() { var item = Selected; if (item?.CanUninstall != true) return; var key = Identity(item); if (!_markedForRemoval.Add(key)) _markedForRemoval.Remove(key); }
    private void Select(int index)
    {
        _selectedIndex = _installed.Count == 0 ? 0 : Math.Clamp(index, 0, _installed.Count - 1);
        _firstVisible = _installed.Count == 0 ? 0 : _selectedIndex / VersionsPerPage * VersionsPerPage;
    }
    private void NavigatePage(int direction)
    {
        if (_installed.Count == 0) return;
        var pageCount = (_installed.Count + VersionsPerPage - 1) / VersionsPerPage;
        var currentPage = _firstVisible / VersionsPerPage;
        var targetPage = Math.Clamp(currentPage + direction, 0, pageCount - 1);
        Select(targetPage * VersionsPerPage);
    }
    private InstalledVersion? Selected => _installed.Count == 0 ? null : _installed[Math.Clamp(_selectedIndex, 0, _installed.Count - 1)];
    private IReadOnlyList<InstalledVersion> RemovalTargets => _installed.Where(item => item.CanUninstall && _markedForRemoval.Contains(Identity(item))).ToArray();
    private static string Identity(InstalledVersion item) => $"{item.Product}|{item.DirectoryPath}";
    private void SetStatus(string text) { lock (_stateGate) _status = text; }
    public void ShowStatus(string text) => SetStatus(text);
    private bool Pressed(KeyboardState state, Keys key) => state.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);
    private bool GamePadPressed(GamePadState state, Buttons button) => state.IsButtonDown(button) && _previousGamePad.IsButtonUp(button);
    private static void SetButtonsEnabled(bool enabled, params StationeryButton[] buttons) { foreach (var button in buttons) button.IsEnabled = enabled; }
    private static string FormatSize(long bytes) { string[] units = ["B", "KB", "MB", "GB", "TB"]; var value = (double)bytes; var unit = 0; while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; } return $"{value:0.#} {units[unit]}"; }
    public void Dispose() => _draw.Dispose();

    private sealed class InstallerProgressReporter(Action<string> report) : IProgress<InstallerProgress>
    {
        public void Report(InstallerProgress value) => report(value.Message);
    }
}
