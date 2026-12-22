namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Storage;
using KifuwarabeGo2026.GameOasis.Storage;
using KifuwarabeGo2026.LobbyGui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Application;

public partial class Game1
{
    // An optional in-process play-room integration can own specialized screen input and catalogs.
    private sealed class BundledPlayRoomCallbacks
    {
        public Func<bool>? IsOpen { get; init; }
        public Func<Point, Point>? BackgroundMousePosition { get; init; }
        public Func<KeyboardState, GameTime, bool, bool>? TryUpdateTournamentSelector { get; init; }
        public Func<Point, bool>? TryDrawTournamentSelector { get; init; }
        public Func<Point, MouseState, bool>? TryClickTournamentSelector { get; init; }
        public Func<char, bool>? TryInputTournamentCharacter { get; init; }
        public Func<Point, bool>? HideBreadcrumb { get; init; }
        public Func<MouseState, Point, bool>? TryHandleReviewMouse { get; init; }
        public Func<Point, bool>? TryHandleInputPopupClick { get; init; }
        public Func<Point, bool>? TryHandleLobbyEditorClick { get; init; }
        public Func<Point, bool>? TryHandleModalClick { get; init; }
        public Func<string, bool>? TryHandleHomeAction { get; init; }
        public Func<Point, bool>? TryHandleLobbyPage { get; init; }
        public Func<string?>? TournamentScreenState { get; init; }
        public Func<string?>? ScreenState { get; init; }
        public Action<KeyboardState, GameTime, bool>? UpdateFrame { get; init; }
        public Action? OpenEngineRegistration { get; init; }
        public Action? OpenEntryRegistration { get; init; }
        public Func<IEngineRegistrationCatalog>? LoadEngineCatalog { get; init; }
        public Func<ICatalogDocumentStore, string, IEngineRegistrationCatalog>? LoadStoredEngineCatalog { get; init; }
        public Func<IReadOnlyDictionary<string, string>>? ReadConnectionNames { get; init; }
        public Func<string, (string LoginName, string LoginPass)?>? ReadLegacyIdentity { get; init; }
    }

    private BundledPlayRoomCallbacks _bundledPlayRoom = new();

    partial void InitializeBundledSession();
    partial void InitializeBundledPlayRoom();
    partial void CompleteBundledPlayRoomOperations();
    partial void CompleteLocalMatchProcessLaunch();
    partial void UpdateLocalMatchLaunchState();
    partial void SynchronizeBundledPlayRoomKeyboard(KeyboardState keyboard);
    partial void DrawBundledPlayRoom(Point backgroundMousePosition);
    partial void DrawBundledPlayRoomOverlays(Point backgroundMousePosition);
    partial void DrawPlayRoomNotifications();
    partial void MarkBundledPlayRoomFrameDrawn();
    partial void UpdateBundledPlayRoomMouseHover(MouseState mouse, Point point);
    partial void HandlePlayRoomMouseClick(Point point, MouseState mouse);
    partial void RouteBundledPlayRoomTextInput(char character);
    partial void OnBundledTextCompositionChanged(TextCompositionState composition);
    partial void OnBundledCompositionReady();
    partial void OnBundledCompositionFailed();
    partial void OnBundledScreenChanged();
    partial void ReturnBundledPlayRoomToLobby();
    partial void DisposeBundledPlayRoom();

    private void OnTextCompositionChanged(TextCompositionState composition) => OnBundledTextCompositionChanged(composition);

    private IReadOnlyDictionary<string, string> LoadPlayRoomConnectionNames() =>
        _bundledPlayRoom.ReadConnectionNames?.Invoke() ?? new Dictionary<string, string>(StringComparer.Ordinal);

    private (string LoginName, string LoginPass)? ReadLegacyEngineIdentity(string engineId) =>
        _bundledPlayRoom.ReadLegacyIdentity?.Invoke(engineId);

    private IEngineRegistrationCatalog LoadLobbyEngineCatalog() =>
        _bundledPlayRoom.LoadEngineCatalog?.Invoke() ??
        EngineCatalog<EngineRegistration>.LoadFromDefaultLocation(
            CatalogDocumentStorage.Default, CatalogDocumentStorage.Paths.EngineListPath,
            null, [], AppContext.BaseDirectory, EngineRegistrationCatalogFormat.Instance);

    private IEngineRegistrationCatalog LoadStoredEngineCatalog(ICatalogDocumentStore store, string path) =>
        _bundledPlayRoom.LoadStoredEngineCatalog?.Invoke(store, path) ??
        EngineCatalog<EngineRegistration>.Load(store, path, EngineRegistrationCatalogFormat.Instance);

    private bool IsNewGlobalKeyPress(KeyboardState keyboard, Keys key) =>
        keyboard.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

    private void UpdateLobbyPagingKeyboard(KeyboardState keyboard, bool acceptsInput)
    {
        if (!acceptsInput || !_inputArmed || _lobbyInput.CurrentPage != LobbyPage.Home ||
            _modalWindows.Current is not null || _isApplicationSettingsOpen || _isConnectorRegistrationOpen ||
            IsConnectorModuleOpen || _isConnectionsOpen ||
            _gameOasisComposition?.PlayingBridge.Board is not null || _gameOasisComposition?.PlayingBridge.IsBusy == true)
            return;

        if (IsNewGlobalKeyPress(keyboard, Keys.PageUp)) _lobbyInput.ChangePage(-1);
        if (IsNewGlobalKeyPress(keyboard, Keys.PageDown)) _lobbyInput.ChangePage(1);
    }
}
