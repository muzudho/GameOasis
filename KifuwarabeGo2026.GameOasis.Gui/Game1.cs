using OasisGo.TournamentRules;
using SharedEngineSelectorCommand = global::GameOasis.Shared.EngineSelector.EngineSelectorCommand;
using SharedEngineSelectorScreen = global::GameOasis.Shared.Gui.EngineSelector.EngineSelectorScreen;
using global::StationeryUI.MonoGame;
using global::StationeryUI.Platform;
namespace KifuwarabeGo2026.GameOasis.Gui;

using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.ConnectionTarget;
using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.Watching;
using KifuwarabeGo2026.GameOasis.Gui.Application.Local.Playing;
using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Casual.Ponnuki;
using KifuwarabeGo2026.GameOasis.Gui.Application.Local.Resting.TournamentRule;
using KifuwarabeGo2026.GameOasis.Gui.Application.Updates;
using KifuwarabeGo2026.GameOasis.Gui.Domain;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.FileSystem;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure;
using KifuwarabeGo2026.GameOasis.Gui.Presentation;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.BoardLens;
using OasisGo.Connectors.Cgos.Gui;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.OnlineMatch.Cgos.Watch;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.GoApps.Formal.LocalMatch.Interval.TournamentRules;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.EditTournamentRule;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.BoardAndReview;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.SelectEntry;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.EntryProfiles;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.EditEntryProfile;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.HeadUpDisplay;
using StationeryUI.MonoGame.Controls.SinglelineTextUnderline;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.SavingOverlay;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.ApplicationSettings;
using StationeryUI.MonoGame.Audio;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.PonnukiProviderSelection;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.LocalMatch;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.LocalMatch.Intermission;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.PopupTrendChart.MoveCommentPanel;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.MoveTrendChart;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.PopupTrendChart;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Board;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.GtpEngine;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.GameOasis;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.TextAreaDialog;
using StationeryUI.MonoGame.Controls;
using StationeryUI.MonoGame.Controls.StickyNote;
using StationeryUI.MonoGame.Controls.PopupNumberUnderline;
using StationeryUI.MonoGame.SpinButton;
using StationeryUI.MonoGame.MessageDialog;
using KifuwarabeGo2026.GameOasis.Gui.Sgf;
using Microsoft.Xna.Framework;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.LocalMatch.Play;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.PlayersComponent;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.CatalogOrder;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.LiveBoardPreview;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.RandomSeedRow;
using KifuwarabeGo2026.GameOasis.Gui.Application.GameOasis;
using KifuwarabeGo2026.GameOasis.Gui.Application.InstallerMaintenance;
using KifuwarabeGo2026.GameOasis.Contracts.Common;
using KifuwarabeGo2026.LobbyGui.Application;
using LobbyPortalLayout = KifuwarabeGo2026.LobbyGui.MonoGame.LobbyPortalLayout;
using KifuwarabeGo2026.PlayRoom.Launching;
using KifuwarabeGo2026.GameOasis.Contracts.PlayRoom;
using KifuwarabeGo2026.Reference.PlayRoomGui.Common;
using KifuwarabeGo2026.Reference.PlayRoomGui.Go;

public partial class Game1 : Game
{
    private int _connectorSelectedIndex;
    private bool _isConnectorRegistrationOpen;
    private string _connectorRegistrationMessage = "";

    private void RefreshConnectorRegistration()
    {
        LoadConnectorGuiModules();
        var builtInItems = LobbyHomePresenter.Catalog.ToList();
        var represented = new HashSet<string>(StringComparer.Ordinal);
        ConfigureBuiltInConnectorHomeItems(builtInItems, represented);
        _lobbyInput.SetCatalog(new[] {
            new LobbyHomeItem(LobbyHomeTarget.Connections, "接続状況", "接続を保ったまま切り替え・対局を見る・切断", LobbyHomeAccent.Platform),
            new LobbyHomeItem(LobbyHomeTarget.AnotherLobby, "別のロビーを開く", "登録情報をコピーした別設定で開発・操作", LobbyHomeAccent.Platform),
        }.Concat(builtInItems.Where(item => item.BeforeLocalApplications)).Concat(LocalApplicationMenu())
            .Concat(builtInItems.Where(item => !item.BeforeLocalApplications)).Concat(
            (_lobbyGuiController.Connectors?.Registrations ?? []).Where(item=>!represented.Contains(item.Id)).Select(item=>
                new LobbyHomeItem(LobbyHomeTarget.Connector, _connectorModules.TryGetValue(item.Id,out var module)?module.Title:item.DisplayName,
                    _connectorModules.TryGetValue(item.Id,out var loaded)?loaded.Caption:"外部コネクター",LobbyHomeAccent.Formal,item.Id)
                { Badge = item.Protocol.ToUpperInvariant() })).ToArray());
    }

    private void HandleConnectorRegistrationClick(Point point)
    {
        var screen = Presentation.Pages.Connectors.ConnectorRegistrationScreen.Default;
        if (screen.Back.IsHit(point)) { _isConnectorRegistrationOpen = false; return; }
        if (_connectorUpdate is not null) return;
        var registrations = _lobbyGuiController.Connectors!.Registrations;
        for (var row = 0; row < 3; row++)
        {
            var index = _connectorSelectedIndex / 3 * 3 + row;
            if (index < registrations.Count && Presentation.Pages.Connectors.ConnectorRegistrationScreen.Row(row).Contains(point))
            { _connectorSelectedIndex = index; _connectorRegistrationMessage = ""; return; }
        }
        if (screen.Previous.IsHit(point) && _connectorSelectedIndex >= 3) { _connectorSelectedIndex = (_connectorSelectedIndex / 3 - 1) * 3; _connectorRegistrationMessage = ""; return; }
        if (screen.Next.IsHit(point) && (_connectorSelectedIndex / 3 + 1) * 3 < registrations.Count) { _connectorSelectedIndex = (_connectorSelectedIndex / 3 + 1) * 3; _connectorRegistrationMessage = ""; return; }
        try
        {
            if (screen.Update.IsHit(point) && registrations.Count > 0)
            {
                var selected = registrations[Math.Clamp(_connectorSelectedIndex, 0, registrations.Count - 1)];
                if (IsConnectorBusy(selected.Id)) _connectorRegistrationMessage = selected.DisplayName + " の接続を終了してから更新してください。";
                else if (KifuwarabeGo2026.GameOasis.Storage.ConnectorPackageUpdater.Supports(selected)) StartConnectorUpdate(selected);
                else _connectorRegistrationMessage = "このコネクターの自動更新元は未登録です。";
                return;
            }
            if (screen.Browse.IsHit(point))
            {
                var executable = _fileDialogService.OpenFile(new OpenFileDialogOptions
                {
                    Title = "Select connector executable (connector.json must be beside it)",
                    Filters = [new FileDialogFilter("Connector executable", ["*.exe"])], CheckFileExists = true,
                });
                if (executable is null) return;
                var entry = KifuwarabeGo2026.GameOasis.Storage.ConnectorManifestFile.LoadForExecutable(executable);
                if (IsConnectorBusy(entry.Id)) { _connectorRegistrationMessage = entry.DisplayName + " の接続を終了してから登録先を変更してください。"; return; }
                SwitchConnectorRegistration(entry);
                _connectorSelectedIndex = _lobbyGuiController.Connectors.Registrations.ToList().FindIndex(item => item.Id == entry.Id);
                _connectorRegistrationMessage = entry.DisplayName + " v" + entry.Version + " を登録しました。";
            }
            else if (screen.Add.IsHit(point) && _lobbyGuiController.Connectors!.NextBundledRegistration is { } bundled)
            {
                _lobbyGuiController.Connectors.AddBundled(bundled.Id);
                _connectorRegistrationMessage = bundled.DisplayName + "を追加しました。";
            }
            else if (screen.Remove.IsHit(point) && registrations.Count > 0)
            {
                var selected = registrations[Math.Clamp(_connectorSelectedIndex, 0, registrations.Count - 1)];
                if (IsConnectorBusy(selected.Id))
                { _connectorRegistrationMessage = selected.DisplayName + " の接続を終了してから削除してください。"; return; }
                _lobbyGuiController.Connectors!.Remove(registrations[Math.Clamp(_connectorSelectedIndex, 0, registrations.Count - 1)].Id);
                UnloadConnectorGuiModule(selected.Id);
                _connectorModuleErrors.Remove(selected.Id);
                _connectorSelectedIndex = Math.Max(0, Math.Min(_connectorSelectedIndex, _lobbyGuiController.Connectors.Registrations.Count - 1));
                _connectorRegistrationMessage = "登録から削除しました。接続設定は保存されています。";
            }
            RefreshConnectorRegistration();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _connectorRegistrationMessage = "登録を変更できませんでした：" + error.Message;
            GuiOperationLog.App("Connector registration rejected", error.Message);
        }
    }

    private const string ProductTitle = "Game Oasis";
    private readonly GraphicsDeviceManager _graphics;
    private readonly IClipboardService _clipboardService;
    private readonly ITextCompositionService _textCompositionService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IDesktopLauncher _desktopInstaller;
    private readonly ITextRasterizer _textRasterizer;
    private readonly IWindowIconService _windowIconService;
    private readonly IInitialWindowLayoutService _initialWindowLayoutService;
    private readonly IPlatformExecutableService _platformExecutableService;
    private readonly Func<WifiConnectionSnapshot> _readWifiConnection;
    private DateTime _nextWifiRefreshUtc;
    private readonly IWindowScreenshotService _windowScreenshotService;
    private readonly IInstallerMaintenanceService _launcherMaintenanceService;
    private Task<GameOasisGuiComposition>? _gameOasisCompositionTask;
    private GameOasisGuiComposition? _gameOasisComposition;
    private PlayRoomLaunchRequest? _pendingLocalMatchRequest;
    private readonly LocalMatchProcessLaunchCoordinator? _localMatchProcessLaunch;
    private readonly LobbyGuiController _lobbyGuiController;
    private readonly LobbyViewState _lobbyViewState;






    private SoundEffect? _placeStoneSound;
    private SoundEffectInstance? _placeStoneSoundInstance;
    private SoundEffect? _upcomingMatchChime;
    private SoundEffectInstance? _upcomingMatchChimeInstance;
    private SoundEffect? _screenshotShutterSound;
    private SoundEffectInstance? _screenshotShutterSoundInstance;
    private SoundEffect? _screenTransitionSound;
    private SoundEffectInstance? _screenTransitionSoundInstance;
    private MouseState _previousMouse;
    private KeyboardState _previousKeyboard;
    private KeyboardState _previousScreenshotKeyboard;
    private string _gtpEngineIntegerInputMessage = "";
    private string _gtpEngineStringInputMessage = "";
    private TextCompositionState _gtpEngineStringComposition = TextCompositionState.Empty;
    private TextCompositionDiagnostics _textCompositionDiagnostics = TextCompositionDiagnostics.Empty;
    private readonly TextBoxController _commentTextArea = new(50_000);
    private string _commentEditorInitialText = "";
    private bool _isCommentEditorOpen;
    private int _commentEditorMoveIndex;
    private GoAppSession? _commentEditorSession;
    private KeyboardState _previousCommentEditorKeyboard;
    private TextCompositionState _commentEditorComposition = TextCompositionState.Empty;
    private bool _isReviewUnsavedChangesConfirmationOpen;
    private ReviewExitAction? _pendingReviewExitAction;
    private readonly TextBoxController _humanPlayerNameTextBox = new(80);
    private KeyboardState _previousHumanPlayerNameKeyboard;
    private readonly TextBoxController _localMatchHandleTextBox = new(240);
    private KeyboardState _previousLocalMatchHandleKeyboard;
    private readonly TextBoxController _playerEditTextBox = new(240);
    private KeyboardState _previousPlayerEditKeyboard;
    private readonly TextBoxController _targetProfileEditTextBox = new(240);
    private KeyboardState _previousClientIdentityProfileEditKeyboard;
    private bool _receivedClientIdentityTextInput;
    private bool _isApplicationSettingsOpen;
    private ApplicationSettingsPage _applicationSettingsPage = ApplicationSettingsPage.Log;
    private readonly LobbyHomeInputCoordinator _lobbyInput = new(new LobbyNavigationController());
    private int _appProviderTabIndex;
    private readonly List<string> _guiLogFiles = new();
    private int _selectedGuiLogIndex = -1;
    private string _applicationSettingsMessage = "";
    private string _lastScreenState = "Title";
    private ScreenInputTrace? _lastScreenInput;
    private ScreenPresentationTrace? _screenWaitingForFirstDraw;
    private ScreenPresentationTrace? _screenAwaitingPresentationConfirmation;
    private bool _inputArmed;



    private double _inputClockSeconds;
    private double _screenshotEffectStartedAt = double.NegativeInfinity;
    private double _screenTransitionStartedAt = double.NegativeInfinity;
    private double _boardLensBannerStartedAt = double.NegativeInfinity;
    private bool _initialWindowLayoutPending = true;
    private WindowClientSize _lastLoggedWindowClientSize = new(-1, -1);
    private Point _lastLoggedWindowPosition = new(int.MinValue, int.MinValue);
    private Keys? _reviewRepeatKey;
    private double _reviewKeyboardNextRepeatAt;
    private int? _reviewMouseRepeatCommand;
    private double _reviewMouseNextRepeatAt;
    private bool _reviewPopupSeekDragging;
    private double _lastReviewPopupSeekClickAt = double.NegativeInfinity;
    private Point _lastReviewPopupSeekClickPoint;
    private int? _lastReadOnlyChartPopupSeekMoveIndex;
    private GoGameRecord? _lastAutoSavedLocalGameRecord;
    private int _ponnukiProviderObservedMoveCount;
    private Task<(bool IsSupported, string Message)>? _restoredAppProviderCheckTask;
    private string _restoredAppProviderCheckPath = "";
    private string _restoredAppProviderCheckId = "";
    private string? _restoredAppProviderCheckFingerprint;
    private int _appProviderSettingsEvaluationGeneration;
    private int _appProviderSettingsEvaluationTaskGeneration;
    private string _appProviderSettingsEvaluationPath = "";
    private Task? _catalogSaveTask;
    private string _catalogSaveMessage = "";
    private Task<GuiReleaseUpdateResult>? _guiReleaseUpdateTask;
    private GuiUpdateProgressDialog? _guiUpdateProgressDialog;
    private MessageDialog? _messageDialog;
    private bool _exitAfterMessageDialog;

    private const double ReviewRepeatInitialDelaySeconds = 0.42d;
    private const double ReviewRepeatIntervalSeconds = 0.075d;
    private const double ReviewPopupDoubleClickSeconds = 0.36d;
    private const int ReviewPopupDoubleClickDistance = 18;
    private const double ScreenshotEffectDurationSeconds = 0.42d;
    private const double ScreenTransitionDurationSeconds = 1.5d;
    private const double BoardLensBannerDurationSeconds = 2.2d;
    private const double BoardLensBannerCompactStartSeconds = 1.35d;
    private const double BoardLensBannerCompactDurationSeconds = 0.55d;

    private bool IsScreenTransitionActive =>
        _inputClockSeconds - _screenTransitionStartedAt is >= 0d and < ScreenTransitionDurationSeconds;

    public Game1(
        IClipboardService clipboardService,
        ITextCompositionService textCompositionService,
        IFileDialogService fileDialogService,
        IDesktopLauncher desktopInstaller,
        ITextRasterizer textRasterizer,
        IWindowIconService windowIconService,
        IInitialWindowLayoutService initialWindowLayoutService,
        IPlatformExecutableService platformExecutableService,
        IWindowScreenshotService windowScreenshotService,
        IInstallerMaintenanceService? launcherMaintenanceService = null,
        IPlayRoomProcessLauncher? playRoomProcessLauncher = null,
        Func<WifiConnectionSnapshot>? readWifiConnection = null,
        global::GameOasis.Shared.LocalApplications.IApplicationLifecycleParticipant? leagueLifecycle = null,
        global::GameOasis.Shared.EngineSelector.EngineLaunchInbox? engineLaunchInbox = null)
    {
        _leagueLifecycle = leagueLifecycle;
        _engineLaunchInbox = engineLaunchInbox;
        _clipboardService = clipboardService;
        _textCompositionService = textCompositionService;
        _textCompositionService.CompositionChanged += OnTextCompositionChanged;
        _textCompositionService.DiagnosticsChanged += OnTextCompositionDiagnosticsChanged;
        _fileDialogService = fileDialogService;
        _desktopInstaller = desktopInstaller;
        _textRasterizer = textRasterizer;
        _windowIconService = windowIconService;
        _initialWindowLayoutService = initialWindowLayoutService;
        _platformExecutableService = platformExecutableService;
        _readWifiConnection = readWifiConnection ?? (() => WifiConnectionSnapshot.Unavailable);
        _windowScreenshotService = windowScreenshotService;
        _launcherMaintenanceService = launcherMaintenanceService ?? UnsupportedInstallerMaintenanceService.Instance;
        _localMatchProcessLaunch = playRoomProcessLauncher is null
            ? null
            : new LocalMatchProcessLaunchCoordinator(playRoomProcessLauncher);
        _gameOasisCompositionTask = GameOasisGuiComposition.CreateAsync().AsTask();
        var bundledConnectors = new List<KifuwarabeGo2026.GameOasis.Application.Catalogs.ConnectorRegistration>();
        AddBundledConnectorRegistrations(bundledConnectors);
        _lobbyGuiController = LobbyGuiComposition.CreateDefault(LoadPlayRoomConnectionNames, LoadLobbyEngineCatalog, ReadLegacyEngineIdentity, bundledConnectors);
        RefreshConnectorRegistration();
        _lobbyViewState = _lobbyGuiController.LoadViewState();
        if (!string.IsNullOrWhiteSpace(_lobbyViewState.CommunicationWarning))
            GuiOperationLog.App("Lobby engine communication fallback", _lobbyViewState.CommunicationWarning);
        (_tournamentRulesSetting, _playingScene, _playRoomInstaller) = InitializeBundledPlayRoom();

        _graphics = new GraphicsDeviceManager(this);
        _graphics.PreferredBackBufferWidth = VirtualScreen.Width;
        _graphics.PreferredBackBufferHeight = VirtualScreen.Height;
        _graphics.SynchronizeWithVerticalRetrace = true;

        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = CreateWindowTitle() + " [PID " + Environment.ProcessId + "]" +
            (KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.IsIsolated ? " [別設定]" : "");
        Window.AllowUserResizing = true;
        Window.TextInput += OnTextInput;
        Window.ClientSizeChanged += OnWindowClientSizeChanged;
        Deactivated += OnGameDeactivated;
        RefreshGuiLogFiles();
        if (_lobbyViewState.DuplicateEngineIdsRepaired)
        {
            _messageDialog = new MessageDialog(
                "ENGINE PROFILE IDS REPAIRED",
                "Duplicate Engine Profile IDs were found and replaced with unique IDs. Restart the GUI before selecting an engine profile.",
                "EXIT");
            _exitAfterMessageDialog = true;
            _session.ActivateModalWindow(ActiveWindowId.MessageDialog);
            GuiOperationLog.App("Repaired duplicate GTP engine profile IDs", "GUI restart required");
        }
    }

    private static string CreateWindowTitle()
    {
        var version = typeof(Game1).Assembly.GetName().Version;
        return version is null
            ? ProductTitle
            : $"{ProductTitle} | v{version.Major}.{version.Minor}.{version.Build}";
    }

    protected override void LoadContent()
    {
        _windowIconService.TryApply(Window.Handle);
        _presentationServices = GoPresentationFactory.Create(GraphicsDevice, Content, _textRasterizer, () => CgosUi);
        TryInitializeOptionalAudio(() =>
        {
            _placeStoneSound = CreatePlaceStoneSound();
            _placeStoneSoundInstance = _placeStoneSound.CreateInstance();
            _upcomingMatchChime = CreateUpcomingMatchChime();
            _upcomingMatchChimeInstance = _upcomingMatchChime.CreateInstance();
            _screenshotShutterSound = ScreenshotShutterSound.Create();
            _screenshotShutterSoundInstance = _screenshotShutterSound.CreateInstance();
            _screenTransitionSound = CreateScreenTransitionSound();
            _screenTransitionSoundInstance = _screenTransitionSound.CreateInstance();
        }, () =>
        {
            _placeStoneSoundInstance?.Dispose(); _placeStoneSoundInstance = null;
            _placeStoneSound?.Dispose(); _placeStoneSound = null;
            _upcomingMatchChimeInstance?.Dispose(); _upcomingMatchChimeInstance = null;
            _upcomingMatchChime?.Dispose(); _upcomingMatchChime = null;
            _screenshotShutterSoundInstance?.Dispose(); _screenshotShutterSoundInstance = null;
            _screenshotShutterSound?.Dispose(); _screenshotShutterSound = null;
            _screenTransitionSoundInstance?.Dispose(); _screenTransitionSoundInstance = null;
            _screenTransitionSound?.Dispose(); _screenTransitionSound = null;
        });
    }

    // 音声が使えなくても対局画面の起動は継続する。
    internal static bool TryInitializeOptionalAudio(Action initialize, Action disable)
    {
        try { initialize(); return true; }
        catch (NoAudioHardwareException)
        {
            disable();
            return false;
        }
    }

    protected override void Update(GameTime gameTime)
    {
        _textCompositionService.Update();
        ApplyInitialWindowLayout();
        LogWindowPositionChange();
        _inputClockSeconds = gameTime.TotalGameTime.TotalSeconds;
        UpdateEngineLaunchToasts();
        LogPresentedScreenFrame();
        TickRemoteConnections();
        CompleteGuiReleaseUpdate();
        CompleteConnectorUpdate();
        CompleteGtpEngineSelectionLoading();
        CompleteCgosEngineProtocolCheck();
        CompleteRestoredAppProviderCheck();
        CompleteAppProviderSettingsEvaluation();
        CompleteCatalogSave();
        CompleteGameOasisComposition();
        CompleteGameOasisPlayingOperation();
        CompleteLocalMatchProcessLaunch();
        UpdateLocalMatchLaunchState();
        var keyboard = Keyboard.GetState();
        var mouse = Mouse.GetState();
        SynchronizeOrArmWindowInput(keyboard, mouse);
        var acceptsInput = IsActive && _inputArmed;
        if (UpdateLifecycleView(mouse, acceptsInput)) { _previousKeyboard = keyboard; base.Update(gameTime); return; }
        LogAutomaticScreenTransition();
        if (IsScreenTransitionActive)
            acceptsInput = false;
        if (acceptsInput && GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed)
        {
            Exit();
        }

        if(_tournamentRuleSelector is null && _session.IsTournamentRulesSelectionDialogOpen)
        {
            _session.CancelTournamentRulesSelectionDialog();OpenGoTournamentRuleSelector();
        }
        if(_tournamentRuleSelector is { } tournamentSelector)
        {
            tournamentSelector.UpdateKeyboard(keyboard,gameTime,_clipboardService,acceptsInput);
            if(acceptsInput)UpdateScreenshotKeyboardInput(keyboard);
            UpdateMouseInput();_previousKeyboard=keyboard;base.Update(gameTime);return;
        }
        EnsureBuiltInGameServerSelector();
        if(_gameServerSelector is { } serverSelector)
        {
            serverSelector.Session.IsReadOnly=_gameServerReadOnly?.Invoke() ?? false;
            serverSelector.UpdateKeyboard(keyboard,gameTime,_clipboardService,acceptsInput);
            if(acceptsInput)UpdateScreenshotKeyboardInput(keyboard);
            UpdateMouseInput();_previousKeyboard=keyboard;base.Update(gameTime);return;
        }
        UpdateConnectorModuleKeyboard(keyboard, gameTime, acceptsInput);
        if (acceptsInput && _isConnectionsOpen && IsNewGlobalKeyPress(keyboard, Keys.Escape)) ReturnToLobbyWithConnections();
        if (acceptsInput && _isConnectorRegistrationOpen && IsNewGlobalKeyPress(keyboard, Keys.Escape))
            _isConnectorRegistrationOpen = false;
        if (acceptsInput)
            UpdateScreenshotKeyboardInput(keyboard);

        UpdateBundledPlayRoomFrame(keyboard, gameTime, acceptsInput);
        base.Update(gameTime);
    }

    private void ApplyInitialWindowLayout()
    {
        if (!_initialWindowLayoutPending)
            return;

        var preferredSize = new WindowClientSize(VirtualScreen.Width, VirtualScreen.Height);
        if (!_initialWindowLayoutService.TryGetInitialClientSize(Window.Handle, preferredSize, out var initialSize))
            return;

        _initialWindowLayoutPending = false;
        GuiOperationLog.App(
            "Initial window layout",
            $"preferred={preferredSize.Width}x{preferredSize.Height}; selected={initialSize.Width}x{initialSize.Height}");
        if (initialSize == preferredSize)
            return;

        _graphics.PreferredBackBufferWidth = initialSize.Width;
        _graphics.PreferredBackBufferHeight = initialSize.Height;
        _graphics.ApplyChanges();
        _initialWindowLayoutService.CenterWindowInWorkingArea(Window.Handle);
    }

    private void OnWindowClientSizeChanged(object? sender, EventArgs e)
    {
        var clientBounds = Window.ClientBounds;
        var clientSize = new WindowClientSize(clientBounds.Width, clientBounds.Height);
        if (clientSize == _lastLoggedWindowClientSize)
            return;

        _lastLoggedWindowClientSize = clientSize;
        GuiOperationLog.App("Window client size changed", $"client={clientSize.Width}x{clientSize.Height}");
    }

    private void LogWindowPositionChange()
    {
        var position = Window.Position;
        if (position == _lastLoggedWindowPosition)
            return;

        _lastLoggedWindowPosition = position;
        GuiOperationLog.App("Window position changed", $"position={position.X},{position.Y}");
    }

    private void OnGameDeactivated(object? sender, EventArgs e)
    {
        _inputArmed = false;
    }

    private void SynchronizeOrArmWindowInput(KeyboardState keyboard, MouseState mouse)
    {
        if (!IsActive || !_inputArmed)
        {
            _previousMouse = mouse;
            _previousKeyboard = keyboard;
            _previousScreenshotKeyboard = keyboard;
            _previousGtpEngineIntegerKeyboard = keyboard;
            _previousGtpEngineKeyboard = keyboard;
            _previousHumanPlayerNameKeyboard = keyboard;
            _previousLocalMatchHandleKeyboard = keyboard;
            _previousCgosConnectionKeyboard = keyboard;
            _previousCgosCredentialKeyboard = keyboard;
            _previousPlayerEditKeyboard = keyboard;
            _previousClientIdentityProfileEditKeyboard = keyboard;
            _tournamentRulesSetting.SynchronizeKeyboardState(keyboard);
        }

        if (IsActive && !_inputArmed &&
            keyboard.GetPressedKeyCount() == 0 &&
            mouse.LeftButton == ButtonState.Released &&
            mouse.MiddleButton == ButtonState.Released &&
            mouse.RightButton == ButtonState.Released)
        {
            _inputArmed = true;
        }
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(11, 13, 18));
        if (DrawLifecycleView(Mouse.GetState().Position)) { DrawEngineLaunchToasts(); base.Draw(gameTime); return; }
        HeadUpDisplayComponent.Default.StickyNoteScreen = GetStickyNoteScreen();
        var backgroundMousePosition = _activeGtpEngineIntegerOption is not null || _activeGtpEngineStringOption is not null
            ? new Point(-1, -1)
            : Mouse.GetState().Position;
        var gameOasisBridge = _gameOasisComposition?.PlayingBridge;
        if(_tournamentRuleSelector is { } tournamentSelector && _presentationServices is not null)
            tournamentSelector.Draw(_presentationServices.Stationery,backgroundMousePosition,_presentationServices.Stationery.DrawBackground);
        else if(_gameServerSelector is { } serverSelector && _presentationServices is not null)
            serverSelector.Draw(_presentationServices.Stationery,backgroundMousePosition,_presentationServices.Stationery.DrawBackground);
        else if (_presentationServices is not null && gameOasisBridge?.Board is { } gameOasisBoard)
        {
            var canSubmit = gameOasisBridge.State == GameOasisPlayingState.Ready && !gameOasisBridge.IsBusy;
            _presentationServices.Presentation.DrawGameOasis(
                gameOasisBoard,
                backgroundMousePosition,
                canSubmit && SupportsGameOasisCapability(gameOasisBoard, GameOasisCapabilityIds.ActionPlayPoint),
                canSubmit && SupportsGameOasisCapability(gameOasisBoard, GameOasisCapabilityIds.ActionPass),
                canSubmit && SupportsGameOasisCapability(gameOasisBoard, GameOasisCapabilityIds.ActionResign),
                gameOasisBridge.State is GameOasisPlayingState.Ready or GameOasisPlayingState.Terminal && !gameOasisBridge.IsBusy,
                gameOasisBridge.LastError);
        }
        else if (_session.UseKind is null)
        {
            if (_presentationServices is not null)
            {
                if (_isConnectionsOpen) DrawConnections(backgroundMousePosition);
                else if (IsConnectorModuleOpen)
                    ActiveConnectorModule?.Draw(backgroundMousePosition);
                else if (_isConnectorRegistrationOpen)
                    Presentation.Pages.Connectors.ConnectorRegistrationScreen.Default.Draw(_presentationServices.Stationery,
                        backgroundMousePosition, _lobbyGuiController.Connectors!.Registrations, _connectorSelectedIndex, IsSelectedConnectorBusy, _connectorRegistrationMessage, _connectorUpdate is not null,
                        _lobbyGuiController.Connectors.NextBundledRegistration);
                else if (_isApplicationSettingsOpen)
                {
                    if (_applicationSettingsPage == ApplicationSettingsPage.RecordFolders)
                        _recordFoldersScreen.Draw(_presentationServices.Stationery, backgroundMousePosition,
                            _recordFolderRows, _recordFoldersPage, _recordFolders.PrimaryRoot ?? "",
                            ResolveRecordFolder, _recordFolders.GetFolder, _canEditRecordFolders, _applicationSettingsMessage);
                    else
                        ApplicationSettingsScreen.Default.Draw(_presentationServices.Stationery, backgroundMousePosition,
                            _applicationSettingsPage, ApplicationSettings.Current.LogRootDirectory,
                            ApplicationSettings.Current.ScreenshotSaveDirectory, _lobbyViewState.ApplicationSettingsPath,
                            _lobbyViewState.EngineSettingsPath, _guiLogFiles, _selectedGuiLogIndex, _applicationSettingsMessage,
                            _lobbyGuiController.Connectors?.GetLogFolders(ApplicationSettings.Current.LogRootDirectory));
                }
                else
                    _presentationServices.Presentation.DrawTitle(_session, backgroundMousePosition,
                        LobbyScreenPresenter.Create(
                            _lobbyInput.CurrentPage,
                            _gameOasisComposition?.Client.State.PlaySpaces ?? [], _lobbyInput.Home),
                        _appProviderTabIndex, false);
            }
        }
        else
            DrawBundledPlayRoom(backgroundMousePosition);

        DrawPlayRoomNotifications();

        if (_presentationServices is not null)
        {
            var boardLensBannerAge = _inputClockSeconds - _boardLensBannerStartedAt;
            if (boardLensBannerAge >= 0d && _session.IsRenParseDisplayEnabled)
            {
                var opacity = Math.Clamp(boardLensBannerAge / 0.12d, 0d, 1d);
                var compactProgress = Math.Clamp(
                    (boardLensBannerAge - BoardLensBannerCompactStartSeconds) /
                    BoardLensBannerCompactDurationSeconds,
                    0d,
                    1d);
                BoardLensBanner.Draw(_presentationServices.Stationery,
                    _session.BoardLensDisplayName,
                    _session.BoardLensAlias,
                    _session.BoardLensGuide,
                    (float)opacity,
                    (float)compactProgress);
            }
            else if (boardLensBannerAge >= 0d && boardLensBannerAge < BoardLensBannerDurationSeconds)
            {
                var opacity = Math.Clamp(
                    (BoardLensBannerDurationSeconds - boardLensBannerAge) / 0.35d,
                    0d,
                    1d);
                BoardLensBanner.Draw(_presentationServices.Stationery,
                    _session.BoardLensDisplayName,
                    _session.BoardLensAlias,
                    _session.BoardLensGuide,
                    (float)opacity,
                    0f);
            }

            var screenshotEffectAge = _inputClockSeconds - _screenshotEffectStartedAt;
            if (screenshotEffectAge >= 0d && screenshotEffectAge < ScreenshotEffectDurationSeconds)
                HeadUpDisplayComponent.Default.ScreenshotEffect.Draw(_presentationServices.Stationery, (float)(screenshotEffectAge / ScreenshotEffectDurationSeconds));

            var screenTransitionAge = _inputClockSeconds - _screenTransitionStartedAt;
            if (screenTransitionAge >= 0d && screenTransitionAge < ScreenTransitionDurationSeconds)
                HeadUpDisplayComponent.Default.ScreenTransition.Draw(_presentationServices.Stationery, (float)(screenTransitionAge / ScreenTransitionDurationSeconds));
        }

        DrawBundledPlayRoomOverlays(backgroundMousePosition);

        if (_presentationServices is not null && _messageDialog is not null)
            _messageDialog.Draw(_presentationServices.Stationery, Mouse.GetState().Position);

        if (_presentationServices is not null && _guiUpdateProgressDialog is not null)
            _guiUpdateProgressDialog.Draw(_presentationServices.Stationery, Mouse.GetState().Position);

        if (_presentationServices is not null && IsCatalogSaveInProgress)
            SavingOverlay.Default.Draw(_presentationServices.Stationery, _catalogSaveMessage);

        var virtualMousePosition = VirtualScreen.ToVirtualPoint(GraphicsDevice.Viewport, Mouse.GetState().Position);
        var hideBreadcrumbForReviewControls =
            _session.CurrentMode.Kind is GoAppModeKind.Reviewing or GoAppModeKind.GameOver &&
            PopupTrendChartRenderer.IsBottomNavigationControlsNearby(virtualMousePosition);
        if (_presentationServices is not null)
            HeadUpDisplayComponent.Default.Breadcrumb.Draw(_presentationServices.Stationery,
                GetScreenBreadcrumb(), visible: !hideBreadcrumbForReviewControls);

        DrawEngineLaunchToasts();
        base.Draw(gameTime);
        _playingScene.MarkFrameDrawn();
        MarkScreenFrameDrawn();
    }

    private void UpdateMouseInput()
    {
        if (!IsActive || !_inputArmed || IsCatalogSaveInProgress) return;

        var mouse = Mouse.GetState();
        var point = VirtualScreen.ToVirtualPoint(GraphicsDevice.Viewport, mouse.Position);
        if (_guiUpdateProgressDialog is not null)
        {
            if (_previousMouse.LeftButton == ButtonState.Released && mouse.LeftButton == ButtonState.Pressed &&
                _guiUpdateProgressDialog.IsCloseHit(point))
            {
                _guiUpdateProgressDialog = null;
                _session.DeactivateModalWindow(ActiveWindowId.MessageDialog);
            }
            _previousMouse = mouse;
            return;
        }
        if (_messageDialog is not null)
        {
            if (_previousMouse.LeftButton == ButtonState.Released && mouse.LeftButton == ButtonState.Pressed && _messageDialog.IsCloseHit(point))
            {
                if (_exitAfterMessageDialog)
                {
                    Exit();
                    _previousMouse = mouse;
                    return;
                }
                _messageDialog = null;
                _session.DeactivateModalWindow(ActiveWindowId.MessageDialog);
            }
            _previousMouse = mouse;
            return;
        }
        if(_tournamentRuleSelector is { } tournamentSelector)
        {
            if(_previousMouse.LeftButton==ButtonState.Released && mouse.LeftButton==ButtonState.Pressed)
                tournamentSelector.Click(point,_presentationServices!.Stationery);
            _previousMouse=mouse;return;
        }
        if(_gameServerSelector is { } selector)
        {
            if(_previousMouse.LeftButton==ButtonState.Released && mouse.LeftButton==ButtonState.Pressed)
                selector.Click(point,_presentationServices!.Stationery);
            _previousMouse=mouse;return;
        }
        if (_isCommentEditorOpen)
        {
            var commentDialog = TextAreaDialog.Default;
            Mouse.SetCursor(commentDialog.IsTextBoxHit(point) ? MouseCursor.IBeam : MouseCursor.Arrow);
            if (_previousMouse.LeftButton == ButtonState.Released && mouse.LeftButton == ButtonState.Pressed)
            {
                commentDialog.SetHasChanges(_commentTextArea.Text != _commentEditorInitialText);
                if (commentDialog.IsTextBoxHit(point) && _presentationServices is not null)
                {
                    _commentTextArea.BeginMouseSelection(
                        commentDialog.GetCaretIndex(_presentationServices.Stationery, point, _commentTextArea.Text),
                        IsShiftDown());
                }
                else if (commentDialog.ApplyButton.IsHit(point))
                {
                    if (_commentTextArea.Text != _commentEditorInitialText) CommitCommentEditor(saveToFile: true);
                    else CancelCommentEditor();
                }
                else if (commentDialog.DiscardButton.IsHit(point))
                {
                    CancelCommentEditor();
                    BeginDiscardTransition();
                }
            }
            else if (mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Pressed &&
                     _commentTextArea.IsMouseSelecting && _presentationServices is not null)
            {
                _commentTextArea.UpdateMouseSelection(
                    commentDialog.GetCaretIndex(_presentationServices.Stationery, point, _commentTextArea.Text));
            }
            else if (mouse.LeftButton == ButtonState.Released)
            {
                _commentTextArea.EndMouseSelection();
            }
            _previousMouse = mouse;
            return;
        }
        if (_isReviewUnsavedChangesConfirmationOpen)
        {
            if (_previousMouse.LeftButton == ButtonState.Released && mouse.LeftButton == ButtonState.Pressed)
            {
                if (HeadUpDisplayComponent.Default.ReviewUnsavedChangesConfirmation.SaveButton.IsHit(point) == true) SavePendingReviewExit();
                else if (HeadUpDisplayComponent.Default.ReviewUnsavedChangesConfirmation.DiscardButton.IsHit(point) == true) CompletePendingReviewExit(discardChanges: true);
                else if (HeadUpDisplayComponent.Default.ReviewUnsavedChangesConfirmation.CancelButton.IsHit(point) == true) CancelPendingReviewExit();
            }
            _previousMouse = mouse;
            return;
        }
        UpdateTextBoxMouseDrag(mouse, point);
        var isGtpEngineOptionInputPopupOpen =
            _activeGtpEngineIntegerOption is not null ||
            _activeGtpEngineStringOption is not null;
        if (isGtpEngineOptionInputPopupOpen)
        {
            Mouse.SetCursor(MouseCursor.Arrow);
        }
        else
        {
            UpdateCatalogOrderDrag(mouse, point);
        var engineErrorLogHovered = _session.UseKind == GoAppUseKind.LocalPlay &&
            PlayersComponent.Default.GetEngineErrorLogHit(point, _session);
        var boardLensButtonHovered = _session.CurrentMode.Kind == GoAppModeKind.Reviewing &&
            BoardAndReviewScreen.Default.Review.BoardLensButton.IsHit(point);
        var boardLensFamilyButtonHovered = _session.CurrentMode.Kind == GoAppModeKind.Reviewing &&
            BoardAndReviewScreen.Default.Review.BoardLensNextButton.IsHit(point);
        var boardLensExitButtonHovered = _session.CurrentMode.Kind == GoAppModeKind.Reviewing &&
            BoardAndReviewScreen.Default.Review.BoardLensExitButton.IsHit(point);
        var boardLensPreviousButtonHovered = _session.CurrentMode.Kind == GoAppModeKind.Reviewing &&
            BoardAndReviewScreen.Default.Review.BoardLensPreviousButton.IsHit(point);
        Mouse.SetCursor(engineErrorLogHovered || boardLensButtonHovered || boardLensFamilyButtonHovered || boardLensExitButtonHovered || boardLensPreviousButtonHovered
            ? MouseCursor.Hand
            : MouseCursor.Arrow);
        if (_variationSession is null)
        {
            UpdateReviewMouseRepeat(mouse, point);
            UpdateReviewPopupSeekDrag(mouse, point);
        }
        }

        if (_previousMouse.LeftButton == ButtonState.Released && mouse.LeftButton == ButtonState.Pressed)
        {
            var pressedAt = DateTimeOffset.Now;
            var inputScreen = GetCurrentScreenState();
            _lastScreenInput = new ScreenInputTrace(pressedAt, inputScreen, point.X, point.Y);
            GuiOperationLog.User("Mouse click", $"screen={inputScreen} x={point.X} y={point.Y}; pressedAt={pressedAt:O}");
            if (TryHandleActiveWindowClick(point))
            {
                _previousMouse = mouse;
                return;
            }
            if (TryHandleGameOasisClick(point))
            {
                _previousMouse = mouse;
                return;
            }

            if (_tournamentRulesSetting.IsTimeInputOpen)
            {
                if (HeadUpDisplayComponent.Default.PopupTimeUnderline.IsTextBoxHit(point, out var part) == true)
                    _tournamentRulesSetting.BeginTimeInputSelection(part,
                        HeadUpDisplayComponent.Default.PopupTimeUnderline.GetCaretIndex(_presentationServices!.Stationery, part, point, _tournamentRulesSetting.TimeInputTexts[part]));
                else
                {
                    var spinHandled = false;
                    if (_presentationServices is not null)
                    {
                        for (var index = 0; index < 3; index++)
                        {
                            var spin = HeadUpDisplayComponent.Default.PopupTimeUnderline.SpinButtons[index];
                            var step = index == 0 ? 1 : 1;
                            if (spin.UpButton.IsHit(point)) { _tournamentRulesSetting.ChangeTimeInput(index, step); spinHandled = true; break; }
                            if (spin.DownButton.IsHit(point)) { _tournamentRulesSetting.ChangeTimeInput(index, -step); spinHandled = true; break; }
                        }
                    }
                    if (!spinHandled && HeadUpDisplayComponent.Default.PopupTimeUnderline.OkButton.IsHit(point) == true)
                        _tournamentRulesSetting.CommitTimeInput();
                    else if (!spinHandled && HeadUpDisplayComponent.Default.PopupTimeUnderline.CancelButton.IsHit(point) == true)
                        _tournamentRulesSetting.CancelTimeInput();
                }
                _previousMouse = mouse;
                return;
            }

            if (_tournamentRulesSetting.IsMoveLimitInputOpen)
            {
                if (HeadUpDisplayComponent.Default.PopupNumberUnderline.IsTextBoxHit(point) == true)
                    _tournamentRulesSetting.BeginMoveLimitInputSelection(
                        HeadUpDisplayComponent.Default.PopupNumberUnderline.GetCaretIndex(_presentationServices!.Stationery, point, _tournamentRulesSetting.MoveLimitInputText), IsShiftDown());
                else
                {
                    var spinHandled = false;
                    if (HeadUpDisplayComponent.Default.PopupNumberUnderline.SpinButtons.Count >= 3)
                    for (var index = 0; index < 3; index++)
                    {
                        var step = index switch { 0 => 100, 1 => 10, _ => 1 };
                        var spinButton = HeadUpDisplayComponent.Default.PopupNumberUnderline.SpinButtons[index];
                        if (spinButton.UpButton.IsHit(point))
                        {
                            _tournamentRulesSetting.ChangeMoveLimitInput(step);
                            spinHandled = true;
                            break;
                        }
                        if (spinButton.DownButton.IsHit(point))
                        {
                            _tournamentRulesSetting.ChangeMoveLimitInput(-step);
                            spinHandled = true;
                            break;
                        }
                    }
                    if (!spinHandled && HeadUpDisplayComponent.Default.PopupNumberUnderline.OkButton.IsHit(point) == true)
                        _tournamentRulesSetting.CommitMoveLimitInput();
                    else if (!spinHandled && HeadUpDisplayComponent.Default.PopupNumberUnderline.CancelButton.IsHit(point) == true)
                        _tournamentRulesSetting.CancelMoveLimitInput();
                }
                _previousMouse = mouse;
                return;
            }

            if (_tournamentRulesSetting.IsKomiInputOpen)
            {
                if (HeadUpDisplayComponent.Default.PopupNumberUnderline.IsTextBoxHit(point) == true)
                    _tournamentRulesSetting.BeginKomiInputSelection(
                        HeadUpDisplayComponent.Default.PopupNumberUnderline.GetCaretIndex(_presentationServices!.Stationery, point, _tournamentRulesSetting.KomiInputText), IsShiftDown());
                else if (HeadUpDisplayComponent.Default.PopupNumberUnderline.StepUpButton?.IsHit(point) == true)
                    _tournamentRulesSetting.ChangeKomiInput(0.5m);
                else if (HeadUpDisplayComponent.Default.PopupNumberUnderline.StepDownButton?.IsHit(point) == true)
                    _tournamentRulesSetting.ChangeKomiInput(-0.5m);
                else if (HeadUpDisplayComponent.Default.PopupNumberUnderline.OkButton.IsHit(point) == true)
                    _tournamentRulesSetting.CommitKomiInput();
                else if (HeadUpDisplayComponent.Default.PopupNumberUnderline.CancelButton.IsHit(point) == true)
                    _tournamentRulesSetting.CancelKomiInput();
                _previousMouse = mouse;
                return;
            }
            if (_activeGtpEngineIntegerOption is not null)
            {
                if (HeadUpDisplayComponent.Default.PopupNumberUnderline.IsTextBoxHit(point) == true)
                {
                    _gtpEngineIntegerOptionTextBox.BeginMouseSelection(
                        HeadUpDisplayComponent.Default.PopupNumberUnderline.GetCaretIndex(_presentationServices!.Stationery, point, _gtpEngineIntegerOptionTextBox.Text),
                        IsShiftDown());
                }
                else if (HeadUpDisplayComponent.Default.PopupNumberUnderline.OkButton.IsHit(point) == true)
                    CommitGtpEngineIntegerInput();
                else if (HeadUpDisplayComponent.Default.PopupNumberUnderline.ClearButton.IsHit(point) == true &&
                         (_activeLocalMatchRandomSeedStone is not null || _activePonnukiRandomSeedRole is not null || _activeCgosRandomSeedStone is not null))
                {
                    _gtpEngineIntegerOptionTextBox.Begin("");
                    _gtpEngineIntegerInputMessage = "EMPTY: AUTO";
                }
                else if (HeadUpDisplayComponent.Default.PopupNumberUnderline.CancelButton.IsHit(point) == true)
                    CancelGtpEngineIntegerInput();
                _previousMouse = mouse;
                return;
            }
            if (_activeGtpEngineStringOption is not null)
            {
                if (_presentationServices is not null && TextInputDialog.IsTextBoxHit(point))
                {
                    _gtpEngineStringOptionTextBox.BeginMouseSelection(
                        HeadUpDisplayComponent.Default.TextInputDialog.GetCaretIndex(_presentationServices!.Stationery, point, _gtpEngineStringOptionTextBox.Text),
                        IsShiftDown());
                }
                else if (TextInputDialog.IsDefaultButtonHit(point))
                    RestoreGtpEngineStringInputDefault();
                else if (TextInputDialog.IsOkButtonHit(point))
                    CommitGtpEngineStringInput();
                else if (TextInputDialog.IsCancelButtonHit(point))
                    CancelGtpEngineStringInput();
                _previousMouse = mouse;
                return;
            }
            if (_session.UseKind is null)
            {
                if (_isConnectionsOpen) HandleConnectionsClick(point);
                else if (IsConnectorModuleOpen)
                {
                    ActiveConnectorModule?.Click(point);
                }
                else if (_isConnectorRegistrationOpen)
                {
                    HandleConnectorRegistrationClick(point);
                }
                else if (_isApplicationSettingsOpen)
                {
                    HandleApplicationSettingsClick(point);
                }
                else if (_session.IsGtpEngineEditPanelOpen)
                {
                    TryHandleGtpEngineEditPanelClick(point);
                }
                else if (_session.IsGtpEngineSelectionDialogOpen)
                {
                    TryHandleGtpEngineSelectionDialogClick(point);
                }
                else if (TryHandleTitleMenuClick(point))
                {
                }
                else if ((_lobbyInput.CurrentPage == LobbyPage.Home ? LobbyPortalLayout.UpdateInstaller : ApplicationSettingsScreen.Default.UpdateButton.Bounds).Contains(point))
                {
                    GuiOperationLog.User("Pressed Installer update button");
                    if (_launcherMaintenanceService.IsSupported)
                    {
                        _launcherMaintenanceService.ShowInteractiveUpdater();
                    }
                    else
                    {
                        _messageDialog = new MessageDialog("INSTALLER UPDATE", _launcherMaintenanceService.UnsupportedReason, "CLOSE");
                        _session.ActivateModalWindow(ActiveWindowId.MessageDialog);
                    }
                }
                else if ((_lobbyInput.CurrentPage == LobbyPage.Home ? LobbyPortalLayout.OpenInstaller : ApplicationSettingsScreen.Default.OpenInstallerButton.Bounds).Contains(point))
                {
                    BeginGuiReleaseUpdate();
                }
                else if ((_lobbyInput.CurrentPage == LobbyPage.Home ? LobbyPortalLayout.Settings : ApplicationSettingsScreen.Default.SettingsButton.Bounds).Contains(point))
                {
                    GuiOperationLog.User("Pressed Settings button");
                    _isApplicationSettingsOpen = true;
                    _session.ActivateModalWindow(ActiveWindowId.ApplicationSettings);
                    RefreshGuiLogFiles();
                }

                _previousMouse = mouse;
                return;
            }

            HandlePlayRoomMouseClick(point, mouse);
        }

        _previousMouse = mouse;
    }

    /// <summary>
    /// モーダル入力は最前面のアクティブウィンドウだけに渡します。
    /// 未移行の画面は従来の分岐へフォールバックします。
    /// </summary>
    private bool TryHandleActiveWindowClick(Point point)
    {
        if (_session.ActiveWindowId != ActiveWindowId.ApplicationSettings) return TryHandlePlayRoomModalClick(point);
        HandleApplicationSettingsClick(point);
        return true;
    }

    private void UpdateScreenshotKeyboardInput(KeyboardState keyboard)
    {
        var controlDown = keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl);
        if (controlDown && keyboard.IsKeyDown(Keys.P) && _previousScreenshotKeyboard.IsKeyUp(Keys.P))
            CaptureWindowScreenshot();

        _previousScreenshotKeyboard = keyboard;
    }

    private void CaptureWindowScreenshot()
    {
        try
        {
            var directory = ApplicationSettings.Current.ScreenshotSaveDirectory;
            Directory.CreateDirectory(directory);
            var filePath = Path.Combine(directory, $"screenshot-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
            var result = _windowScreenshotService.SaveActiveWindow(filePath);
            _screenshotEffectStartedAt = _inputClockSeconds;
            PlayScreenshotShutterSound();
            _applicationSettingsMessage = "SCREENSHOT SAVED: " + Path.GetFileName(filePath);
            GuiOperationLog.User("Captured window screenshot", filePath);
            GuiOperationLog.App("Screenshot diagnostics", result.Diagnostics);
        }
        catch (Exception ex)
        {
            _applicationSettingsMessage = "SCREENSHOT ERROR: " + ex.Message;
            ApplicationErrorLog.Write("SCREENSHOT", "Could not capture the game window.", ex);
        }
    }

    private static bool IsShiftDown(KeyboardState keyboard) =>
        keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);

    private void UpdateCatalogOrderDrag(MouseState mouse, Point point)
    {
        if (_session.ActiveWindowId != ActiveWindowId.CatalogOrderEditor)
            return;

        UpdateCatalogOrderDrag(_session.TournamentRulesOrderEditor, mouse, point);
        UpdateCatalogOrderDrag(_session.GtpEngineOrderEditor, mouse, point);
        UpdateCatalogOrderDrag(_session.CgosConnectionOrderEditor, mouse, point);
        UpdateCatalogOrderDrag(_session.PlayerOrderEditor, mouse, point);
    }

    private void UpdateCatalogOrderDrag<T>(CatalogOrderEditor<T> editor, MouseState mouse, Point point)
    {
        if (!editor.IsOpen || editor.DraggedIndex < 0)
        {
            return;
        }

        if (mouse.LeftButton == ButtonState.Released)
        {
            editor.EndDrag();
            return;
        }

        if (CatalogOrderPresenter.GetCatalogOrderCardHit(point, editor) is { } index)
        {
            editor.DragTo(index);
        }
    }

    private void OpenEngineLog()
    {
        var logPath = ApplicationErrorLog.FilePath;
        _desktopInstaller.OpenTextFile(logPath);
    }

    private void CompleteGameOasisComposition()
    {
        var task = _gameOasisCompositionTask;
        if (task is null || !task.IsCompleted) return;
        _gameOasisCompositionTask = null;
        if (task.IsCompletedSuccessfully)
        {
            _gameOasisComposition = task.Result;
            _playingScene.AttachGameOasisPlayerBridge(_gameOasisComposition.PlayerParticipationBridge);
            _playingScene.AttachGameOasisPlayerBridge(_gameOasisComposition.SecondaryPlayerParticipationBridge);
            _playingScene.AttachGameOasisLocalMatchLifecycle(_gameOasisComposition.LocalMatchLifecycle);
            GuiOperationLog.App("Game Oasis GUI connected", $"playSpaces={_gameOasisComposition.Client.State.PlaySpaces.Count}");
            if (_pendingLocalMatchRequest is { } pendingRequest)
                HandlePlayRoomLaunchResult(_playRoomInstaller.Launch(pendingRequest), "LOCAL MATCH");
        }
        else
        {
            GuiOperationLog.App("Game Oasis GUI connection failed", task.Exception?.GetBaseException().ToString() ?? "Unknown error");
            if (_pendingLocalMatchRequest is not null)
            {
                _pendingLocalMatchRequest = null;
                ShowMessage("Game Oasis could not be initialized. The queued local match was not started.", "LOCAL MATCH");
            }
        }
    }

    private void CompleteGameOasisPlayingOperation()
    {
        var bridge = _gameOasisComposition?.PlayingBridge;
        if (bridge is null || !bridge.Update()) return;

        var detail = bridge.LastError is null
            ? $"state={bridge.State}"
            : $"state={bridge.State}; code={bridge.LastError.Code}; message={bridge.LastError.Message}";
        GuiOperationLog.App("Game Oasis GUI operation completed", detail);
    }

    private bool BeginGameOasisSession(PlaySpaceTypeId playSpaceTypeId)
    {
        var composition = _gameOasisComposition;
        if (composition is null)
        {
            ShowMessage("Game Oasis is still connecting. Please try again.", "GAME OASIS");
            return true;
        }

        if (!composition.Client.State.PlaySpaces.Any(entry => entry.TypeId == playSpaceTypeId))
        {
            ShowMessage($"The play-space is not available: {playSpaceTypeId.Value}", "GAME OASIS");
            return true;
        }

        if (!GameOasisSessionPresets.TryCreate(playSpaceTypeId, out var configuration))
        {
            ShowMessage(
                $"This play-space is registered, but its configuration screen is not implemented yet: {playSpaceTypeId.Value}",
                "GAME OASIS");
            return true;
        }

        var bridge = composition.PlayingBridge;
        if (!bridge.BeginOpen(playSpaceTypeId, configuration))
        {
            ShowMessage($"Game Oasis cannot start while its state is {bridge.State}.", "GAME OASIS");
            return true;
        }

        GuiOperationLog.User("Started Game Oasis session", $"playSpace={playSpaceTypeId.Value}");
        return true;
    }

    private bool TryHandleGameOasisClick(Point point)
    {
        var bridge = _gameOasisComposition?.PlayingBridge;
        var board = bridge?.Board;
        if (bridge is null || board is null) return false;

        if (!bridge.IsBusy)
        {
            if (bridge.State is GameOasisPlayingState.Ready or GameOasisPlayingState.Terminal &&
                GameOasisBoardPanel.IsCloseHit(point))
                bridge.BeginClose();
            else if (bridge.State == GameOasisPlayingState.Ready)
            {
                if (SupportsGameOasisCapability(board, GameOasisCapabilityIds.ActionPass) &&
                    GameOasisBoardPanel.IsPassHit(point)) bridge.BeginPass();
                else if (SupportsGameOasisCapability(board, GameOasisCapabilityIds.ActionResign) &&
                         GameOasisBoardPanel.IsResignHit(point)) bridge.BeginResign();
                else if (SupportsGameOasisCapability(board, GameOasisCapabilityIds.ActionPlayPoint) &&
                         BoardRenderer.TryGetBoardIntersection(point, board.BoardSize, out var intersection))
                    bridge.BeginPlay(intersection.X, intersection.Y);
            }
        }

        // An active Game Oasis board owns the screen, including clicks outside the board.
        return true;
    }

    private bool SupportsGameOasisCapability(GuiBoardView board, string capabilityId) =>
        _gameOasisComposition?.Client.State.PlaySpaces
            .FirstOrDefault(entry => entry.TypeId == board.PlaySpaceTypeId)?
            .Capabilities.Contains(capabilityId, StringComparer.Ordinal) == true &&
        _gameOasisComposition.PlayingBridge.SupportsAction(board.PlaySpaceTypeId, capabilityId);

    private void BeginGuiReleaseUpdate()
    {
        if (_guiReleaseUpdateTask is not null) return;
        GuiOperationLog.User("Pressed open launcher button");
        _guiUpdateProgressDialog = new GuiUpdateProgressDialog();
        _session.ActivateModalWindow(ActiveWindowId.MessageDialog);
        _guiReleaseUpdateTask = GuiReleaseUpdater.OpenInstallerAsync(_guiUpdateProgressDialog.Report);
    }

    private void CompleteGuiReleaseUpdate()
    {
        var task = _guiReleaseUpdateTask;
        if (task is null || !task.IsCompleted) return;
        _guiReleaseUpdateTask = null;
        try
        {
            var result = task.GetAwaiter().GetResult();
            GuiOperationLog.User("Open launcher completed", result.Message);
            if (result.DidStartInstaller) Exit();
            else
            {
                _guiUpdateProgressDialog = null;
                ShowMessage(result.Message, "OPEN INSTALLER");
            }
        }
        catch (Exception ex)
        {
            GuiOperationLog.App("Open launcher failed", ex.ToString());
            (_guiUpdateProgressDialog ??= new GuiUpdateProgressDialog()).Fail(GuiOperationLog.FilePath, ex.Message);
        }
    }

    private bool TryHandleTitleMenuClick(Point point)
    {
        if (_lobbyInput.CurrentPage == LobbyPage.Home && LobbyPortalLayout.Connectors.Contains(point))
        {
            _isConnectorRegistrationOpen = true;
            _connectorRegistrationMessage = "";
            return true;
        }
        if (_lobbyInput.CurrentPage != LobbyPage.Home && TitleScreen.Default.BackButton.IsHit(point))
        {
            _lobbyInput.OpenHome();
            GuiOperationLog.User("Pressed title menu Back button", $"page={_lobbyInput.CurrentPage}");
            return true;
        }

        if (_lobbyInput.CurrentPage == LobbyPage.Home)
        {
            if (LobbyPortalLayout.Previous.Contains(point))
            { _lobbyInput.ChangePage(-1); return true; }
            if (LobbyPortalLayout.Next.Contains(point))
            { _lobbyInput.ChangePage(1); return true; }
        }
        if (_lobbyInput.CurrentPage == LobbyPage.Home &&
            TitleScreen.Default.GetHomeTargetHit(point, _lobbyInput.Home) is { } homeTarget)
        {
            var action = _lobbyInput.Activate(homeTarget);
            switch (action)
            {
                case LobbyHomeAction.RegisterLocalApplication: RegisterLocalApplication(); break;
                case LobbyHomeAction.OpenLocalApplication:
                    if(LobbyPortalLayout.HitCard(point,_lobbyInput.Home.VisibleItems.Count) is { } appSlot && _lobbyInput.Home.VisibleItems[appSlot].ModuleId is { } appId)OpenLocalApplication(appId);
                    break;
                case LobbyHomeAction.OpenConnections: OpenConnections(); break;
                case LobbyHomeAction.OpenAnotherLobby: StartAnotherLobby(); break;
                case LobbyHomeAction.OpenConnector:
                    if (LobbyPortalLayout.HitCard(point,_lobbyInput.Home.VisibleItems.Count) is { } connectorSlot &&
                        _lobbyInput.Home.VisibleItems[connectorSlot].ModuleId is { } moduleId) OpenConnectorModule(moduleId);
                    break;
                case LobbyHomeAction.ManageEngineProfiles:
                    _session.OpenGtpEngineManagementDialog();
                    GuiOperationLog.User("Opened engine profile management", "source=title");
                    break;
                case LobbyHomeAction.ManageEntryProfiles:
                    _session.OpenEntryProfileManagementDialog();
                    GuiOperationLog.User("Opened entry profile management", "source=title");
                    break;
                case LobbyHomeAction.OpenGameOasis:
                    GuiOperationLog.User("Opened Game Oasis", "Navigate from title to play-space selection");
                    break;
                default:
                    return TryHandleBundledHomeAction(action);
            }

            return true;
        }

        if (_lobbyInput.CurrentPage == LobbyPage.GameOasis)
        {
            var presentation = LobbyGameOasisPresenter.Create(_gameOasisComposition?.Client.State.PlaySpaces ?? []);
            if (TitleScreen.GetGameOasisPlaySpaceHit(point, presentation.VisibleItems.Count) is { } visibleIndex &&
                presentation.Select(visibleIndex) is { } intent)
                return BeginGameOasisSession(intent.PlaySpaceTypeId);
        }

        return TryHandleBundledLobbyPage(point);
    }

    private void HandlePlayRoomLaunchResult(PlayRoomLaunchResult result, string title)
    {
        if (result.IsAccepted) return;
        GuiOperationLog.App("Play-room launch failed",
            $"request={result.RequestId}; code={result.ErrorCode}; status={result.Status}; message={result.Message}");
        ShowMessage(result.Message ?? "The play-room could not be started.", title);
    }

    private bool IsLocalPlayUseKind() =>
        _session.UseKind is GoAppUseKind.LocalPlay or GoAppUseKind.LocalApps;

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if(_tournamentRuleSelector is { } tournamentSelector){tournamentSelector.InputCharacter(e.Character);return;}
        if(_gameServerSelector is { } selector){selector.InputCharacter(e.Character);return;}
        if (TryInputConnectorModuleCharacter(e.Character)) return;
        if (_isCommentEditorOpen)
        {
            _commentTextArea.TryInputCharacter(e.Character);
            return;
        }
        if (_activeGtpEngineIntegerOption is not null)
        {
            if (char.IsDigit(e.Character) || (e.Character == '-' && _gtpEngineIntegerOptionTextBox.CaretIndex == 0))
                _gtpEngineIntegerOptionTextBox.TryInputCharacter(e.Character);
            return;
        }
        if (_activeGtpEngineStringOption is not null)
        {
            if (!_gtpEngineStringOptionTextBox.TryInputCharacter(e.Character))
                _gtpEngineStringInputMessage = $"TEXT IS TOO LONG (MAX {GtpEngineGuiOptionSpec.MaximumTextLength})";
            return;
        }
        if (!IsActive || !_inputArmed) return;

        // モーダル表示中の入力欄を、背後の画面に残った編集状態より優先します。
        if (_session.IsGtpEngineEditPanelOpen && TryInputGtpEngineEditCharacter(e.Character))
        {
            return;
        }

        if (TryInputPlayerEditCharacter(e.Character)) return;

        if (TryInputClientIdentityProfileEditCharacter(e.Character))
        {
            _receivedClientIdentityTextInput = true;
            return;
        }

        if (TryInputHumanPlayerNameCharacter(e.Character)) return;

        if (TryInputLocalMatchHandleCharacter(e.Character)) return;

        if (TryInputCgosCredentialCharacter(e.Character)) return;

        if (TryInputCgosConnectionEditCharacter(e.Character))
        {
            return;
        }

        if (TryInputGtpEngineEditCharacter(e.Character))
        {
            return;
        }

        _tournamentRulesSetting.TryInputCharacter(e.Character);
    }

    private void OnTextCompositionChanged(TextCompositionState composition)
    {
        if (_isCommentEditorOpen)
        {
            _commentEditorComposition = composition;
            return;
        }
        if (_session.IsPlayerEditPanelOpen && _session.ActivePlayerEditField is not null)
        {
            _session.SetPlayerEditComposition(composition);
            return;
        }
        _session.SetPlayerEditComposition(TextCompositionState.Empty);
        _gtpEngineStringComposition = _activeGtpEngineStringOption is null
            ? TextCompositionState.Empty
            : composition;
    }

    private void OnTextCompositionDiagnosticsChanged(TextCompositionDiagnostics diagnostics) =>
        _textCompositionDiagnostics = diagnostics;

    private enum ReviewExitAction { BackToHome, UsePosition }

    private void BeginCatalogSave(string message, Action save)
    {
        if (IsCatalogSaveInProgress)
            return;

        _catalogSaveMessage = message;
        _catalogSaveTask = Task.Run(save);
    }

    private void CompleteCatalogSave()
    {
        if (_catalogSaveTask is not { IsCompleted: true } saveTask)
            return;

        try
        {
            saveTask.GetAwaiter().GetResult();
            GuiOperationLog.App("Saved catalog", _catalogSaveMessage);
        }
        catch (Exception ex)
        {
            ApplicationErrorLog.Write("CATALOG SAVE", "Could not save catalog settings.", ex);
        }
        finally
        {
            _catalogSaveTask = null;
            _catalogSaveMessage = "";
        }
    }

    private void ShowMessage(string message, string caption)
    {
        _messageDialog = new MessageDialog(caption, message);
        _session.ActivateModalWindow(ActiveWindowId.MessageDialog);
    }

    private string? _pendingLobbySettingsEngineId;

    private void HandleApplicationSettingsClick(Point point)
    {
        if (_applicationSettingsPage == ApplicationSettingsPage.RecordFolders)
        {
            HandleRecordFoldersClick(point);
            return;
        }

        var settingsScreen = ApplicationSettingsScreen.Default;
        if (settingsScreen.BackButton.IsHit(point))
        {
            GuiOperationLog.User("Pressed settings Back button");
            _isApplicationSettingsOpen = false;
            _session.DeactivateModalWindow(ActiveWindowId.ApplicationSettings);
            return;
        }

        if (settingsScreen.GetTabHit(point) is { } page)
        {
            _applicationSettingsPage = page;
            _applicationSettingsMessage = "";
            GuiOperationLog.User("Changed settings tab", page.ToString());
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.Sound)
        {
            if (settingsScreen.StoneSoundTestButton.IsHit(point))
            {
                PlayPlaceStoneSound();
                _applicationSettingsMessage = "PLAYED: STONE";
            }
            else if (settingsScreen.DiscardSoundTestButton.IsHit(point))
            {
                PlayScreenTransitionSound();
                _applicationSettingsMessage = "PLAYED: DISCARD";
            }
            else if (settingsScreen.ShutterSoundTestButton.IsHit(point))
            {
                PlayScreenshotShutterSound();
                _applicationSettingsMessage = "PLAYED: SHUTTER";
            }
            else if (settingsScreen.MatchAlarmSoundTestButton.IsHit(point))
            {
                PlayUpcomingMatchChime();
                _applicationSettingsMessage = "PLAYED: MATCH ALARM";
            }
            else return;
            GuiOperationLog.User("Tested application sound", _applicationSettingsMessage);
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.Log && settingsScreen.LogRootLink.IsHit(point))
        {
            GuiOperationLog.User("Pressed log folder Browse button");
            var selectedPath = _fileDialogService.SelectFolder(new FolderDialogOptions
            {
                InitialDirectory = ApplicationSettings.Current.LogRootDirectory,
                Title = "Select the folder for application logs.",
            });
            if (selectedPath is not null)
            {
                try
                {
                    var previous = ApplicationSettings.Current.LogRootDirectory;
                    ApplicationSettings.Save(selectedPath);
                    GuiOperationLog.User("Changed log folder", $"from={previous} to={ApplicationSettings.Current.LogRootDirectory}");
                    _applicationSettingsMessage = "SAVED. New log files will use this folder.";
                    RefreshGuiLogFiles();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    _applicationSettingsMessage = "ERROR: " + ex.Message;
                    ApplicationErrorLog.Write("SETTINGS", "Could not save the log folder.", ex);
                }
            }
            else
            {
                GuiOperationLog.User("Cancelled log folder selection");
            }
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.Services && settingsScreen.RecordFoldersButton.IsHit(point))
        {
            OpenRecordFolders();
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.OtherFolders && settingsScreen.ScreenshotFolderLink.IsHit(point))
        {
            GuiOperationLog.User("Pressed screenshot folder Browse button");
            var selectedPath = _fileDialogService.SelectFolder(new FolderDialogOptions
            {
                InitialDirectory = Directory.Exists(ApplicationSettings.Current.ScreenshotSaveDirectory)
                    ? ApplicationSettings.Current.ScreenshotSaveDirectory
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                Title = "Select the folder for window screenshots.",
            });
            if (selectedPath is not null)
            {
                try
                {
                    ApplicationSettings.SaveScreenshotDirectory(selectedPath);
                    _applicationSettingsMessage = "SAVED. Ctrl + P screenshots will use this folder.";
                    GuiOperationLog.User("Changed screenshot save folder", ApplicationSettings.Current.ScreenshotSaveDirectory);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    _applicationSettingsMessage = "ERROR: " + ex.Message;
                    ApplicationErrorLog.Write("SETTINGS", "Could not save the screenshot folder.", ex);
                }
            }
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.Other && settingsScreen.ApplicationSettingsFileLink.IsHit(point))
        {
            OpenSettingsFolder(ApplicationSettings.FilePath, "application settings");
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.Other && settingsScreen.EngineSettingsFileLink.IsHit(point))
        {
            OpenSettingsFolder(_lobbyViewState.EngineSettingsPath, "engine settings");
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.Log && settingsScreen.NextLogFoldersButton.IsHit(point) &&
            _lobbyGuiController.Connectors?.GetLogFolders(ApplicationSettings.Current.LogRootDirectory).Count is > 2 and var folderCount)
        {
            settingsScreen.NextLogFolderPage(folderCount);
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.Log && settingsScreen.IsSelectedLogOpenBadgeHit(point, _selectedGuiLogIndex))
        {
            var path = _guiLogFiles[_selectedGuiLogIndex];
            OpenGuiLog(path, "Pressed Open log badge");
            return;
        }

        if (_applicationSettingsPage == ApplicationSettingsPage.Log && settingsScreen.GetLogItemHit(point, _guiLogFiles.Count) is { } index)
        {
            _selectedGuiLogIndex = index;
            _applicationSettingsMessage = Path.GetFileName(_guiLogFiles[index]);
            GuiOperationLog.User("Selected GUI log", _applicationSettingsMessage);
            OpenGuiLog(_guiLogFiles[index], "Opened GUI log link");
            return;
        }
    }

    private void OpenGuiLog(string path, string action)
    {
        GuiOperationLog.User(action, Path.GetFileName(path));
        try
        {
            var result = _desktopInstaller.OpenFileWithPreferredApplication(path, "code");
            _applicationSettingsMessage = result == DesktopOpenResult.PreferredApplication
                ? "OPENED IN CODE"
                : "CODE NOT FOUND; OPENED WITH DEFAULT APP";
        }
        catch (Exception ex)
        {
            _applicationSettingsMessage = "ERROR: " + ex.Message;
            ApplicationErrorLog.Write("OPEN GUI LOG", "Could not open the selected GUI log.", ex);
        }
    }

    private void OpenSettingsFolder(string filePath, string description)
    {
        try
        {
            var directory = Path.GetDirectoryName(filePath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new InvalidOperationException("Settings folder is unavailable.");
            }

            Directory.CreateDirectory(directory);
            _desktopInstaller.RevealFile(filePath);
            _applicationSettingsMessage = $"OPENED {description.ToUpperInvariant()} FOLDER";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _applicationSettingsMessage = "ERROR: " + ex.Message;
            ApplicationErrorLog.Write("OPEN SETTINGS FOLDER", $"Could not open the {description} folder.", ex);
        }
    }

    private void RefreshGuiLogFiles()
    {
        _guiLogFiles.Clear();
        var directory = Path.Combine(ApplicationSettings.Current.LogRootDirectory, "Gui");
        if (Directory.Exists(directory))
        {
            _guiLogFiles.AddRange(Directory.EnumerateFiles(directory, "*.log", SearchOption.TopDirectoryOnly)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .Take(4));
        }
        _selectedGuiLogIndex = _guiLogFiles.Count > 0 ? 0 : -1;
    }

    private void LogAutomaticScreenTransition()
    {
        var current = GetCurrentScreenState();
        if (current == _lastScreenState)
            return;

        var changedAt = DateTimeOffset.Now;
        var input = _lastScreenInput;
        if (input is not null && changedAt - input.PressedAt > TimeSpan.FromSeconds(30))
            input = null;
        GuiOperationLog.App("Screen changed",
            $"from={_lastScreenState} to={current}; breadcrumb={GetScreenBreadcrumb()}; changedAt={changedAt:O}" +
            (input is null ? "; trigger=automatic" : $"; elapsedFromButton={FormatElapsedMilliseconds(changedAt - input.PressedAt)}ms"));
        _screenWaitingForFirstDraw = new ScreenPresentationTrace(current, changedAt, input);
        _lastScreenInput = null;
        // Board Lens の案内は操作した画面だけで表示し、画面遷移先へ持ち越さない。
        _boardLensBannerStartedAt = double.NegativeInfinity;
        _lastScreenState = current;
    }

    /// <summary>
    /// Draw完了後のフレームはGameループによって提示されます。次のUpdateへ到達した時点で、
    /// そのフレームが提示済みであることを操作ログへ記録します。
    /// </summary>
    private void LogPresentedScreenFrame()
    {
        if (_screenAwaitingPresentationConfirmation is not { } trace)
            return;

        _screenAwaitingPresentationConfirmation = null;
        var confirmedAt = DateTimeOffset.Now;
        var detail = $"screen={trace.Screen}; confirmedAt={confirmedAt:O}; " +
                     $"elapsedFromStateChange={FormatElapsedMilliseconds(confirmedAt - trace.StateChangedAt)}ms";
        if (trace.Input is { } input)
            detail += $"; elapsedFromButton={FormatElapsedMilliseconds(confirmedAt - input.PressedAt)}ms; " +
                      $"buttonScreen={input.Screen} x={input.X} y={input.Y}";
        else
            detail += "; trigger=automatic";
        GuiOperationLog.App("Screen first frame presented", detail);
    }

    private void MarkScreenFrameDrawn()
    {
        if (_screenWaitingForFirstDraw is not { } trace || trace.Screen != GetCurrentScreenState())
            return;

        _screenWaitingForFirstDraw = null;
        _screenAwaitingPresentationConfirmation = trace;
    }

    private static string FormatElapsedMilliseconds(TimeSpan elapsed) =>
        Math.Max(0d, elapsed.TotalMilliseconds).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    private sealed record ScreenInputTrace(DateTimeOffset PressedAt, string Screen, int X, int Y);
    private sealed record ScreenPresentationTrace(string Screen, DateTimeOffset StateChangedAt, ScreenInputTrace? Input);

    private void BeginDiscardTransition()
    {
        _screenTransitionStartedAt = _inputClockSeconds;
        PlayScreenTransitionSound();
    }

    private string GetCurrentScreenState()
    {
        var screen = _tournamentRuleSelector is { } tournamentSelector ? tournamentSelector.Session.IsEditing ? "TournamentRules/Properties" : "TournamentRules/Select" : _gameServerSelector is { } selector ? selector.Session.IsEditing ? "GameServers/Properties" : "GameServers/Select" : _isConnectionsOpen ? "Connections/List"
            : IsConnectorModuleOpen
            ? ActiveConnectorModule!.ScreenPath
            : _isConnectorRegistrationOpen ? "Connectors/Registration"
            : _isApplicationSettingsOpen
            ? "Application settings"
            : _session.UseKind is null
                ? $"Title/{_lobbyInput.CurrentPage}"
                : _session.UseKind == GoAppUseKind.LocalPlay
                    ? _playingScene.IsInitialPositionConciergeVisible
                        ? "Formal/LocalMatch/InitialPositionConcierge"
                        : $"Formal/LocalMatch/{_session.CurrentMode.Kind}"
                    : $"Formal/OnlineMatch.Cgos/{_session.CgosConnectionFlowKind}/{_session.CurrentMode.Kind}";

        var overlay = _guiUpdateProgressDialog is not null
            ? "GuiUpdateProgress"
            : _messageDialog is not null
                ? "MessageDialog"
                : _session.ActiveWindowId != ActiveWindowId.None
                    ? _session.ActiveWindowId.ToString()
                    : "";
        return string.IsNullOrEmpty(overlay) ? screen : $"{screen}/Window={overlay}";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Window.TextInput -= OnTextInput;
            _textCompositionService.CompositionChanged -= OnTextCompositionChanged;
            _textCompositionService.DiagnosticsChanged -= OnTextCompositionDiagnosticsChanged;
            Window.ClientSizeChanged -= OnWindowClientSizeChanged;
            Deactivated -= OnGameDeactivated;
            _localMatchProcessLaunch?.Dispose();
            DisposeLocalApplicationHandles();
            _remoteConnections.Dispose();
            foreach (var (id, lifetime) in _connectorModuleLifetimes) ReleaseConnectorGuiModule(id, lifetime);
            _connectorModules.Clear();
            _connectorModuleLifetimes.Clear();
            _applicationResumeLease?.Dispose();
            _gameOasisComposition?.Dispose();
            _playingScene.Dispose();
            _upcomingMatchChimeInstance?.Dispose();
            _upcomingMatchChime?.Dispose();
            _screenshotShutterSoundInstance?.Dispose();
            _screenshotShutterSound?.Dispose();
            _screenTransitionSoundInstance?.Dispose();
            _screenTransitionSound?.Dispose();
            _placeStoneSoundInstance?.Dispose();
            _placeStoneSound?.Dispose();
            _presentationServices?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void PlayPlaceStoneSound(float volume = 1f, float pitch = 0f, float pan = 0f)
    {
        if (_placeStoneSoundInstance is null || _placeStoneSoundInstance.State == SoundState.Playing)
        {
            return;
        }

        _placeStoneSoundInstance.Volume = volume;
        _placeStoneSoundInstance.Pitch = pitch;
        _placeStoneSoundInstance.Pan = pan;
        _placeStoneSoundInstance.Play();
    }

    private void PlayUpcomingMatchChime()
    {
        if (_upcomingMatchChimeInstance is null)
        {
            return;
        }

        if (_upcomingMatchChimeInstance.State == SoundState.Playing)
        {
            _upcomingMatchChimeInstance.Stop();
        }

        _upcomingMatchChimeInstance.Volume = 0.72f;
        _upcomingMatchChimeInstance.Play();
    }

    private void PlayScreenshotShutterSound()
    {
        if (_screenshotShutterSoundInstance is null)
            return;

        if (_screenshotShutterSoundInstance.State == SoundState.Playing)
            _screenshotShutterSoundInstance.Stop();

        _screenshotShutterSoundInstance.Volume = 0.72f;
        _screenshotShutterSoundInstance.Play();
    }

    private void PlayScreenTransitionSound()
    {
        if (_screenTransitionSoundInstance is null)
            return;

        if (_screenTransitionSoundInstance.State == SoundState.Playing)
            _screenTransitionSoundInstance.Stop();

        _screenTransitionSoundInstance.Volume = 0.38f;
        _screenTransitionSoundInstance.Play();
    }

    private static SoundEffect CreateScreenTransitionSound()
    {
        const int sampleRate = 44100;
        const float duration = 1.5f;
        var sampleCount = (int)(sampleRate * duration);
        var buffer = new byte[sampleCount * sizeof(short)];
        uint noiseState = 0xB16B00B5;

        for (var i = 0; i < sampleCount; i++)
        {
            var time = i / (float)sampleRate;
            noiseState = noiseState * 1664525u + 1013904223u;
            var noise = ((noiseState >> 8) / 8388607.5f) - 1f;
            var crackle = MathF.Sign(noise) * MathF.Pow(MathF.Abs(noise), 4.2f);
            var buzzFrequency = 72f + time * 94f;
            var buzz = MathF.Sin(MathF.Tau * buzzFrequency * time) * 0.15f;
            var pulse = 0.42f + 0.58f * MathF.Pow(MathF.Abs(MathF.Sin(MathF.Tau * (6f + time * 4f) * time)), 6f);
            var envelope = Math.Clamp(time / 0.035f, 0f, 1f) * Math.Clamp((duration - time) / 0.18f, 0f, 1f);
            var wave = (crackle * 0.72f * pulse + buzz) * envelope;
            var sample = (short)(Math.Clamp(wave, -1f, 1f) * short.MaxValue * 0.68f);
            buffer[i * 2] = (byte)(sample & 0xff);
            buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xff);
        }

        return new SoundEffect(buffer, sampleRate, AudioChannels.Mono);
    }

    private static SoundEffect CreateUpcomingMatchChime()
    {
        const int sampleRate = 44100;
        const float duration = 0.82f;
        var sampleCount = (int)(sampleRate * duration);
        var buffer = new byte[sampleCount * sizeof(short)];

        for (var i = 0; i < sampleCount; i++)
        {
            var t = i / (float)sampleRate;
            var wave = CreateBellTone(t, 0f, 0.34f, 659.25f) +
                       CreateBellTone(t, 0.38f, 0.40f, 783.99f);
            var sample = (short)(Math.Clamp(wave, -1f, 1f) * short.MaxValue * 0.52f);
            buffer[i * 2] = (byte)(sample & 0xff);
            buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xff);
        }

        return new SoundEffect(buffer, sampleRate, AudioChannels.Mono);

        static float CreateBellTone(float time, float start, float toneDuration, float frequency)
        {
            var localTime = time - start;
            if (localTime < 0f || localTime >= toneDuration)
            {
                return 0f;
            }

            var attack = Math.Clamp(localTime / 0.012f, 0f, 1f);
            var tail = Math.Clamp((toneDuration - localTime) / 0.045f, 0f, 1f);
            var envelope = attack * tail * MathF.Exp(-4.2f * localTime);
            var fundamental = MathF.Sin(MathF.Tau * frequency * localTime);
            var secondPartial = MathF.Sin(MathF.Tau * frequency * 2.01f * localTime) * 0.34f;
            var thirdPartial = MathF.Sin(MathF.Tau * frequency * 3.97f * localTime) * 0.16f;
            return (fundamental + secondPartial + thirdPartial) * envelope;
        }
    }

    private static SoundEffect CreatePlaceStoneSound()
    {
        const int sampleRate = 44100;
        const float duration = 0.09f;
        var sampleCount = (int)(sampleRate * duration);
        var buffer = new byte[sampleCount * sizeof(short)];

        for (var i = 0; i < sampleCount; i++)
        {
            var t = i / (float)sampleRate;
            var envelope = MathF.Exp(-42f * t);
            var wave = MathF.Sin(MathF.Tau * 520f * t) * 0.55f + MathF.Sin(MathF.Tau * 210f * t) * 0.45f;
            var sample = (short)(wave * envelope * short.MaxValue * 0.55f);
            buffer[i * 2] = (byte)(sample & 0xff);
            buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xff);
        }

        return new SoundEffect(buffer, sampleRate, AudioChannels.Mono);
    }
}
