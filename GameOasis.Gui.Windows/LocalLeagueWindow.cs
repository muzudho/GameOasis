namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.EngineSelector;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using global::GameOasis.Shared.LocalApplications;
using global::StationeryUI.MonoGame;
using global::StationeryUI.MonoGame.Controls.Button;
using global::StationeryUI.Windows;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.SelectEntry;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

internal sealed class LocalLeagueWindow : Game
{
    private sealed record Provider(LocalLeagueGameDefinition Game, string Executable);
    private sealed record Candidate(LeaguePlayer Player, LocalApplicationEngine Engine)
    {
        internal EngineLaunchConfiguration Launch => new(Engine.Executable, Engine.WorkingDirectory, Engine.Arguments);
    }
    private sealed record EntryChoice(Candidate Candidate, string? Fingerprint, int Priority, string Status);
    private sealed record ProtocolCheck(Candidate Candidate, string Fingerprint, CancellationTokenSource Cancellation,
        Task<EngineProtocolCheckResult> Task);
    private sealed class ProtocolBatch(Candidate[] candidates)
    {
        internal Candidate[] Candidates { get; } = candidates;
        internal int Started { get; set; }
        internal int Confirmed { get; set; }
        internal int Failed { get; set; }
        internal int Skipped { get; set; }
        internal bool Stopping { get; set; }
    }
    private enum Picker { None, Entry, Setup }

    private const int DefaultInterval = 15;
    private const int HourlyRotation = 0;
    private static readonly int[] Intervals = [1, 5, 10, 15, 20, 30, 45, 60, 75, HourlyRotation];
    private static readonly int[] Jitters = [0, 10, 30, 60, 120, 300];
    private const int PlayerPageSize = 5;
    private const int FixturePageSize = 7;
    private const int PickerPageSize = SelectEntryScreen.PageSize;
    private const int GamePageSize = 4;
    private static readonly TimeSpan BatchProtocolTimeout = TimeSpan.FromSeconds(20);
    private static readonly Color Muted = new(180, 195, 195);
    private static readonly Color UnconfirmedEntry = new(255, 191, 120);
    private static readonly Color MissingExecutable = new(255, 181, 181);

    private readonly GraphicsDeviceManager graphics;
    private readonly LocalApplicationRequest request;
    private readonly LocalLeagueSetupStore setups = new(Path.Combine(LobbyDataDirectory.Root, "LocalApplications", "LeagueSetups"));
    private readonly Provider[] providers;
    private readonly PlayerSelectorRenderer playerSelector = new();
    private readonly SelectEntryScreen entryScreen = SelectEntryScreen.Default;
    private readonly List<Candidate> players = [];
    private readonly Dictionary<int, LeagueOutcome> outcomes = [];
    private readonly Button[] intervalChoices = Intervals.Select((minutes, index) =>
        new Button(new Rectangle(1284, 357 + index * 46, 210, 46),
            minutes == HourlyRotation ? "毎時の開始枠" : $"{minutes} 分間隔", .41f)).ToArray();

    private readonly Button close = new(new(1524, 126, 220, 52), "CLOSE", .36f);
    private readonly Button create = new(new(176, 220, 280, 54), "リーグを作成する", .42f);
    private readonly Button load = new(new(474, 220, 236, 54), "設定を開く", .42f);
    private readonly Button save = new(new(1185, 220, 244, 54), "設定を保存", .42f);
    private readonly Button statusEditor = new(new(830, 923, 262, 56), "エディターで開く", .37f);
    private readonly Button protocolErrorEditor = new(new(1380, 370, 250, 48), "エディターで開く", .36f);
    private readonly IDesktopLauncher desktop = new WindowsDesktopLauncher();
    private readonly Button ruleButton = new(new(1444, 220, 300, 54), "", .42f);
    private readonly Button[] ruleModeButtons =
    [
        new(new(470, 364, 300, 56), "固定", .45f),
        new(new(810, 364, 300, 56), "ランダム", .45f),
        new(new(1150, 364, 300, 56), "混合", .45f),
    ];
    private readonly Button[] stockModeButtons =
    [
        new(new(470, 520, 300, 56), "整数", .45f),
        new(new(810, 520, 300, 56), "盤面積に対する割合", .37f),
        new(new(1150, 520, 300, 56), "ランダム", .45f),
    ];
    private readonly Button rulesOk = new(new(1170, 725, 280, 56), "OK", .45f);
    private static readonly string[] RuleModes = ["fixed", "random", "mixed"];
    private static readonly string[] StockModes = ["integer", "percentage", "random"];
    private readonly Button pairing = new(new(970, 305, 298, 52), "", .37f);
    private readonly Button interval = new(new(1284, 305, 210, 52), "", .41f);
    private readonly Button jitter = new(new(1510, 305, 234, 52), "", .38f);
    private readonly Button add = new(new(196, 822, 256, 52), "参加者を追加", .42f);
    private readonly Button playerPrev = new(new(562, 822, 98, 52), "PREV", .34f);
    private readonly Button playerNext = new(new(728, 822, 98, 52), "NEXT", .34f);
    private readonly Button fixturePrev = new(new(1422, 822, 98, 52), "PREV", .34f);
    private readonly Button fixtureNext = new(new(1620, 822, 98, 52), "NEXT", .34f);
    private readonly Button folder = new(new(1122, 923, 304, 56), "棋譜フォルダーを開く", .38f);
    private readonly Button start = new(new(1440, 923, 140, 56), "予約", .46f);
    private readonly Button stop = new(new(1598, 923, 146, 56), "一時停止", .42f);
    private readonly Button batchCheck = new(new(1066, 880, 340, 48), "一括確認", .34f);
    private readonly Button skipCheck = new(new(1422, 880, 228, 48), "スキップ", .34f);
    private readonly Button[] gameButtons;
    private readonly Button gamePrev = new(new(740, 220, 98, 54), "PREV", .34f);
    private readonly Button gameNext = new(new(920, 220, 98, 54), "NEXT", .34f);

    private ScreenCanvas? canvas;
    private KfwStationeryDrawingTools? drawing;
    private Provider? provider;
    private Candidate[] candidates = [];
    private LeagueFixture[] schedule = [];
    private LocalLeagueSetup[] savedSetups = [];
    private Picker picker;
    private EntryChoice[] selectionChoices = [];
    private EngineProtocolHistory protocolHistory = new("");
    private ProtocolCheck? protocolCheck;
    private ProtocolBatch? protocolBatch;
    private string? protocolMessage;
    private string? batchSummary;
    private bool IsChecking => protocolCheck is not null || protocolBatch is not null;
    private int pickerPage;
    private int pickerSelection = -1;
    private int playerToReplace;
    private int playerPage;
    private int fixturePage;
    private int gamePage;
    private int activeGame = -1;
    private bool reverse = true;
    private int intervalMinutes = DefaultInterval;
    private int jitterSeconds;
    private bool intervalOpen;
    private bool rulesOpen;
    private LeagueRuleSelection ruleSelection = new();
    private Guid? reservationId;
    private DateTime refreshAt;
    private MouseState previousMouse;
    private KeyboardState previousKeyboard;
    private string status;
    private string? statusError;
    private string? setupPath;
    private string? archive;

    private LocalLeagueWindow(string requestPath)
    {
        request = LocalApplicationRequest.Read(requestPath);
        providers = ReadProviders(out var error);
        status = error ?? "";
        statusError = error;
        gameButtons = providers.Select((item, index) =>
            new Button(new Rectangle(176 + index % GamePageSize * 196, 305, 172, 52), item.Game.DisplayName, .46f)).ToArray();
        graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720,
            SynchronizeWithVerticalRetrace = true,
        };
        Window.AllowUserResizing = true;
        Window.Title = $"Game Oasis | Local League Setup [PID {Environment.ProcessId}]";
        IsMouseVisible = true;
        Content.RootDirectory = "Content";
    }

    internal static void Run(string path)
    {
        try
        {
            using var window = new LocalLeagueWindow(path);
            window.Run();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            ApplicationErrorLog.Initialize(DateTimeOffset.Now);
            ApplicationErrorLog.Write("LOCAL LEAGUE", "The league window could not run.", error);
            Environment.ExitCode = 1;
        }
        finally
        {
            LocalLeagueRun.DeleteTemporary(path);
        }
    }

    protected override void LoadContent()
    {
        new WindowsWindowIconService().TryApply(Window.Handle);
        var surface = new ScreenCanvas(GraphicsDevice, Content);
        canvas = surface;
        drawing = new KfwStationeryDrawingTools(surface, new WindowsTextRasterizer(),
            (center, radius, black) => surface.DrawCircle(center, radius, black ? new Color(20, 24, 28) : new Color(235, 235, 228)))
        {
            GameOasisLogo = Content.Load<Texture2D>("Brand/GameOasisLogo"),
        };
    }

    protected override void UnloadContent()
    {
        CancelEntryCheck();
        drawing?.Dispose();
        canvas?.Dispose();
        base.UnloadContent();
    }

    protected override void Update(GameTime gameTime)
    {
        CompleteEntryCheck();
        AdvanceProtocolBatch();
        var now = DateTime.UtcNow;
        if (reservationId is { } id && now >= refreshAt)
        {
            refreshAt = now.AddSeconds(1);
            RefreshReservation(id);
        }

        var mouse = Mouse.GetState();
        var keyboard = Keyboard.GetState();
        if (IsActive && drawing is not null)
        {
            RefreshButtons();
            if (keyboard.IsKeyDown(Keys.Escape) && previousKeyboard.IsKeyUp(Keys.Escape))
            {
                if (picker != Picker.None) ClosePicker();
                else if (rulesOpen) rulesOpen = false;
                else if (intervalOpen) intervalOpen = false;
                else Exit();
            }
            else if (mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released)
                Click(drawing.ToVirtualPoint(mouse.Position));
        }
        previousMouse = mouse;
        previousKeyboard = keyboard;
        base.Update(gameTime);
    }

    private Provider[] ReadProviders(out string? problem)
    {
        return PlayRoomHostRegistry.ReadLeagueServices(out problem)
            .OrderBy(service => service.Game.HourlyStartMinute ?? 60)
            .ThenBy(service => service.Game.DisplayName, StringComparer.CurrentCulture)
            .Select(service => new Provider(service.Game, service.Executable)).ToArray();
    }

    private void SelectGame(Provider next)
    {
        provider = next;
        ruleSelection = new();
        rulesOpen = false;
        gamePage = Array.IndexOf(providers, next) / GamePageSize;
        if (intervalMinutes == HourlyRotation && next.Game.HourlyStartMinute is null)
            intervalMinutes = 60;
        protocolHistory = new(ProtocolLabel);
        players.Clear();
        playerPage = 0;
        setupPath = null;
        candidates = (from entry in request.Entries
                      join engine in request.Engines on entry.EngineId equals engine.Id
                      select new Candidate(new(entry.Id, entry.Name, engine.Executable, engine.Arguments,
                          engine.WorkingDirectory, entry.Options) { OptionsPreset = entry.OptionsPreset }, engine)).ToArray();
        Preview();
    }

    private void Preview()
    {
        schedule = LocalLeague.RoundRobin(players.Select(player => player.Player).ToArray(), reverse).ToArray();
        fixturePage = 0;
        outcomes.Clear();
        status = players.Count < 2 ? "エントリーを２件以上選んでください。" : $"{schedule.Length} 局";
    }

    private void RefreshButtons()
    {
        var idle = reservationId is null;
        create.IsEnabled = idle && providers.Length > 0;
        load.IsEnabled = idle;
        save.IsEnabled = idle && provider is not null;
        foreach (var button in gameButtons) button.IsEnabled = idle;
        gamePrev.IsEnabled = idle && gamePage > 0;
        gameNext.IsEnabled = idle && (gamePage + 1) * GamePageSize < providers.Length;
        intervalChoices[^1].IsEnabled = provider?.Game.HourlyStartMinute is not null;
        intervalChoices[^1].Label = provider is { } selectedProvider
            ? $"毎時の{selectedProvider.Game.HourlyWindowMinutes ?? LocalLeagueGameDefinition.DefaultHourlyWindowMinutes}分枠"
            : "毎時の開始枠";
        pairing.IsEnabled = interval.IsEnabled = idle;
        ruleButton.IsEnabled = idle && provider?.Game.SupportsRuleSelection == true;
        ruleButton.Label = ruleSelection.Mode switch
        {
            "random" => "対局ルール：ランダム",
            "mixed" => "対局ルール：混合",
            _ => "対局ルール：固定",
        };
        jitter.IsEnabled = idle && intervalMinutes != HourlyRotation;
        interval.Label = intervalMinutes == HourlyRotation && provider is { } game
            ? $"毎時 {game.Game.HourlyStartMinute:00}分 ▼" : $"{intervalMinutes} 分間隔 ▼";
        jitter.Label = jitterSeconds == 0 ? "ジッターなし" : $"ジッター ±{jitterSeconds} 秒";
        pairing.Label = reverse ? "先後を入れ替えて各組２局" : "各組１局";
        add.IsEnabled = idle && players.Count < candidates.Length;
        playerPrev.IsEnabled = playerPage > 0;
        playerNext.IsEnabled = (playerPage + 1) * PlayerPageSize < players.Count;
        fixturePrev.IsEnabled = fixturePage > 0;
        fixtureNext.IsEnabled = (fixturePage + 1) * FixturePageSize < schedule.Length;
        folder.IsEnabled = archive is not null;
        start.IsEnabled = idle && schedule.Length > 0;
        stop.IsEnabled = !idle;
    }

    private static Rectangle PlayerBounds(int slot) => new(192, 460 + slot * 68, 576, 58);
    private static Button RemoveButton(int slot) => new(new(778, 468 + slot * 68, 66, 42), "×", .42f);

    private void Click(Point point)
    {
        if (picker != Picker.None) { ClickPicker(point); return; }
        if (rulesOpen)
        {
            if (rulesOk.IsHit(point)) { rulesOpen = false; return; }
            for (var index = 0; index < RuleModes.Length; index++)
                if (ruleModeButtons[index].IsHit(point))
                    ruleSelection = ruleSelection with { Mode = RuleModes[index] };
            if (ruleSelection.Mode != "fixed")
                for (var index = 0; index < StockModes.Length; index++)
                    if (stockModeButtons[index].IsHit(point))
                        ruleSelection = ruleSelection with { StockMode = StockModes[index] };
            return;
        }
        if (close.IsHit(point)) { Exit(); return; }
        if (intervalOpen)
        {
            intervalOpen = false;
            for (var index = 0; index < intervalChoices.Length; index++)
            {
                if (!intervalChoices[index].IsHit(point)) continue;
                intervalMinutes = Intervals[index];
                if (jitterSeconds * 2 >= intervalMinutes * 60) jitterSeconds = 0;
                break;
            }
            return;
        }
        if (create.IsHit(point))
        {
            reverse = true;
            intervalMinutes = DefaultInterval;
            jitterSeconds = 0;
            SelectGame(providers[0]);
            return;
        }
        if (HasStatusError && statusEditor.IsHit(point))
        {
            if (ErrorDetailsText.Open(desktop, "ローカルリーグ", status) is { } failure)
                status = statusError = status + Environment.NewLine + failure;
            return;
        }
        if (load.IsHit(point)) { OpenSetups(); return; }
        if (provider is null) return;
        if (save.IsHit(point)) { SaveSetup(announce: true); return; }
        if (ruleButton.IsHit(point)) { rulesOpen = true; return; }
        if (gamePrev.IsHit(point)) { gamePage--; return; }
        if (gameNext.IsHit(point)) { gamePage++; return; }
        for (var index = gamePage * GamePageSize; index < Math.Min(gameButtons.Length, (gamePage + 1) * GamePageSize); index++)
            if (gameButtons[index].IsHit(point) && provider != providers[index]) { SelectGame(providers[index]); return; }
        if (pairing.IsHit(point)) { reverse = !reverse; Preview(); return; }
        if (interval.IsHit(point)) { intervalOpen = true; return; }
        if (jitter.IsHit(point))
        {
            var available = Jitters.Where(seconds => seconds * 2 < intervalMinutes * 60).ToArray();
            jitterSeconds = NextChoice(available, jitterSeconds);
            return;
        }
        if (add.IsHit(point)) { OpenEntries(players.Count); return; }
        if (playerPrev.IsHit(point)) { playerPage--; return; }
        if (playerNext.IsHit(point)) { playerPage++; return; }
        if (fixturePrev.IsHit(point)) { fixturePage--; return; }
        if (fixtureNext.IsHit(point)) { fixturePage++; return; }
        if (folder.IsHit(point)) { OpenArchive(); return; }
        if (start.IsHit(point)) { StartLeague(); return; }
        if (stop.IsHit(point)) { StopLeague(); return; }
        if (reservationId is not null || outcomes.Count > 0) return;
        for (var slot = 0; slot < PlayerPageSize; slot++)
        {
            var index = playerPage * PlayerPageSize + slot;
            if (index >= players.Count) break;
            if (PlayerBounds(slot).Contains(point)) { OpenEntries(index); return; }
            if (!RemoveButton(slot).IsHit(point)) continue;
            players.RemoveAt(index);
            playerPage = Math.Min(playerPage, Math.Max(0, (players.Count - 1) / PlayerPageSize));
            Preview();
            return;
        }
    }

    private bool HasStatusError => !string.IsNullOrEmpty(statusError) && statusError == status;
    private bool HasProtocolError => picker == Picker.Entry && pickerSelection >= 0 && !IsChecking && !string.IsNullOrEmpty(protocolMessage);

    private static int NextChoice(int[] values, int selected) => values[(Array.IndexOf(values, selected) + 1) % values.Length];

    private string ProtocolLabel => provider!.Game.ProtocolLabel ?? provider.Game.EngineProtocol.ToUpperInvariant();

    private EntryChoice GetChoice(Candidate candidate)
    {
        var protocol = provider!.Game.EngineProtocol;
        var fingerprint = candidate.Launch.GetFingerprint();
        var confirmed = fingerprint is not null &&
            ((candidate.Engine.LaunchFingerprint is null || candidate.Engine.LaunchFingerprint == fingerprint) &&
                candidate.Engine.ConfirmedProtocols.Contains(protocol, StringComparer.OrdinalIgnoreCase) ||
                EngineProtocolConfirmations.Contains(protocol, fingerprint));
        return new(candidate, fingerprint, protocolHistory.Priority(fingerprint, confirmed), protocolHistory.Describe(fingerprint, confirmed));
    }

    private void OpenEntries(int index)
    {
        playerToReplace = index;
        protocolMessage = null;
        batchSummary = null;
        picker = Picker.Entry;
        RefreshEntryChoices(index < players.Count ? players[index] : null);
    }

    private void RefreshEntryChoices(Candidate? selected)
    {
        selectionChoices = candidates.Where(candidate => !players.Contains(candidate) || candidate == selected)
            .Select(GetChoice).OrderBy(choice => choice.Priority).ToArray();
        pickerSelection = selected is null ? -1 : Array.FindIndex(selectionChoices, choice => choice.Candidate == selected);
        pickerPage = Math.Max(0, pickerSelection / PickerPageSize);
    }

    private void BeginProtocolBatch()
    {
        var queue = selectionChoices.Where(choice => choice.Fingerprint is not null)
            .DistinctBy(choice => choice.Fingerprint).Select(choice => choice.Candidate).ToArray();
        if (queue.Length == 0) return;

        batchSummary = null;
        protocolBatch = new(queue);
        AdvanceProtocolBatch();
    }

    private void AdvanceProtocolBatch()
    {
        if (protocolBatch is not { } batch || protocolCheck is not null) return;
        if (batch.Stopping || batch.Started == batch.Candidates.Length)
        {
            var heading = batch.Stopping ? "停止しました" : "一括確認完了";
            var remaining = batch.Candidates.Length - batch.Confirmed - batch.Failed - batch.Skipped;
            var pending = remaining > 0 ? $" · 未実施 {remaining}" : "";
            batchSummary = $"{heading} · 確認済み {batch.Confirmed} · 失敗 {batch.Failed} · スキップ {batch.Skipped}{pending}";
            protocolBatch = null;
            return;
        }

        var candidate = batch.Candidates[batch.Started++];
        pickerSelection = Array.FindIndex(selectionChoices, choice => choice.Candidate == candidate);
        pickerPage = Math.Max(0, pickerSelection / PickerPageSize);
        if (!BeginEntryCheck(candidate, BatchProtocolTimeout)) batch.Skipped++;
    }

    private void StopChecking()
    {
        if (protocolBatch is { } batch) batch.Stopping = true;
        protocolCheck?.Cancellation.Cancel();
    }

    private bool BeginEntryCheck(Candidate candidate, TimeSpan? maximumWait = null)
    {
        var launch = candidate.Launch;
        if (launch.GetFingerprint() is not { } fingerprint)
        {
            RefreshEntryChoices(candidate);
            return false;
        }
        if (EngineExecutableGuard.IsGuiApplication(launch.Executable, launch.Arguments))
        {
            protocolMessage = EngineExecutableGuard.GuiSelectedMessage;
            return false;
        }
        var selectedProvider = provider!;
        var protocol = selectedProvider.Game.EngineProtocol;
        var cancellation = new CancellationTokenSource();
        protocolMessage = "確認中…";
        protocolCheck = new(candidate, fingerprint, cancellation,
            Task.Run(() => selectedProvider.Game.ProvidesEngineProtocolCheck
                ? LocalApplicationEngineProtocolService.CheckAsync(selectedProvider.Executable, protocol, launch, maximumWait, cancellation.Token)
                : EngineProtocolProbe.CheckAsync(launch, protocol, maximumWait, cancellation.Token)));
        return true;
    }

    private void CompleteEntryCheck()
    {
        if (protocolCheck is not { Task.IsCompleted: true } check) return;
        protocolCheck = null;
        var canceled = check.Cancellation.IsCancellationRequested || check.Task.IsCanceled;
        check.Cancellation.Dispose();
        if (check.Task.IsFaulted) _ = check.Task.Exception;
        if (canceled || picker != Picker.Entry)
        {
            if (protocolBatch is { Stopping: false } skipped) skipped.Skipped++;
            protocolMessage = null;
            return;
        }

        if (check.Candidate.Launch.GetFingerprint() != check.Fingerprint)
        {
            if (protocolBatch is { } changed) changed.Failed++;
            protocolMessage = "起動条件が変わりました。もう一度確認してください。";
            RefreshEntryChoices(check.Candidate);
            return;
        }
        var result = check.Task.IsCompletedSuccessfully ? check.Task.Result :
            new EngineProtocolCheckResult(false, "エンジンの確認を完了できませんでした。");
        if (result.Confirmed)
        {
            try { EngineProtocolConfirmations.Record(provider!.Game.EngineProtocol, check.Fingerprint); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                result = new(false, error.Message);
            }
        }
        if (protocolBatch is { } batch)
        {
            if (result.Confirmed) batch.Confirmed++;
            else batch.Failed++;
        }
        protocolHistory.Record(check.Fingerprint, result);
        protocolMessage = result.Confirmed ? null : result.Message;
        RefreshEntryChoices(check.Candidate);
    }

    private void CancelEntryCheck()
    {
        if (protocolCheck is not { } check) return;
        protocolCheck = null;
        check.Cancellation.Cancel();
        _ = check.Task.ContinueWith(task =>
        {
            _ = task.Exception;
            check.Cancellation.Dispose();
        }, TaskScheduler.Default);
    }

    private void ClosePicker()
    {
        StopChecking();
        picker = Picker.None;
    }

    private void OpenSetups()
    {
        try
        {
            savedSetups = setups.Load(request.Entries);
            pickerSelection = -1;
            pickerPage = 0;
            picker = Picker.Setup;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { status = statusError = error.Message; }
    }

    private int PickerCount => picker == Picker.Entry ? selectionChoices.Length : savedSetups.Length;

    private void ClickPicker(Point point)
    {
        if (entryScreen.CancelButton.IsHit(point)) { ClosePicker(); return; }
        if (picker == Picker.Entry)
        {
            if (HasProtocolError && protocolErrorEditor.IsHit(point))
            {
                if (ErrorDetailsText.Open(desktop, "ローカルリーグのプロトコル確認", protocolMessage!) is { } failure)
                    protocolMessage += Environment.NewLine + failure;
                return;
            }
            if (batchCheck.IsHit(point))
            {
                if (protocolBatch is null) BeginProtocolBatch();
                else StopChecking();
                return;
            }
            if (skipCheck.IsHit(point) && protocolBatch is not null)
            {
                protocolCheck?.Cancellation.Cancel();
                return;
            }
            if (!IsChecking && pickerSelection >= 0 && entryScreen.CheckProtocolButton.IsHit(point))
            {
                batchSummary = null;
                BeginEntryCheck(selectionChoices[pickerSelection].Candidate);
                return;
            }
        }
        if (IsChecking) return;
        if (entryScreen.PreviousButton.IsHit(point) && pickerPage > 0) { pickerPage--; return; }
        if (entryScreen.NextButton.IsHit(point) && (pickerPage + 1) * PickerPageSize < PickerCount) { pickerPage++; return; }
        if (entryScreen.GetEntryItemHit(point, pickerPage, PickerPageSize, PickerCount) is { } index)
        {
            pickerSelection = index;
            protocolMessage = null;
            return;
        }
        if (!entryScreen.SelectButton.IsHit(point) || pickerSelection < 0) return;
        if (picker == Picker.Entry)
        {
            var item = selectionChoices[pickerSelection].Candidate;
            if (GetChoice(item).Priority != 0)
            {
                RefreshEntryChoices(item);
                return;
            }
            if (playerToReplace == players.Count) players.Add(item);
            else players[playerToReplace] = item;
            playerPage = playerToReplace / PlayerPageSize;
            Preview();
        }
        else
        {
            var saved = savedSetups[pickerSelection];
            var match = providers.FirstOrDefault(value => value.Game.GameKey == saved.Game);
            if (match is null) { status = "この設定の対局サービスを登録してください。"; picker = Picker.None; return; }
            reverse = saved.Reverse;
            intervalMinutes = saved.RotatingHour ? HourlyRotation
                : saved.IntervalMinutes is > 0 and var minutes && Intervals.Contains(minutes) ? minutes : DefaultInterval;
            jitterSeconds = Jitters.Contains(saved.JitterSeconds) && saved.JitterSeconds * 2 < intervalMinutes * 60
                ? saved.JitterSeconds : 0;
            SelectGame(match);
            if (match.Game.SupportsRuleSelection && saved.RuleSelection is { } savedRules)
                ruleSelection = savedRules;
            foreach (var id in saved.EntryIds)
                if (candidates.FirstOrDefault(candidate => candidate.Player.EntryId == id) is { } player)
                    players.Add(player);
            Preview();
            var unavailable = saved.EntryIds.Length - players.Count;
            var unconfirmed = players.Count(player => GetChoice(player).Priority != 0);
            status = unavailable > 0 ? $"設定を読み込みました · 現在使えないエントリー {unavailable} 件"
                : unconfirmed > 0 ? $"設定を読み込みました · 要確認 {unconfirmed} 件"
                : $"設定を読み込みました · {players.Count} 人";
        }
        picker = Picker.None;
    }

    private bool SaveSetup(bool announce)
    {
        try
        {
            setupPath = setups.Save(setupPath, provider!.Game.GameKey, reverse, players.Select(player => player.Player.EntryId),
                intervalMinutes == HourlyRotation ? 60 : intervalMinutes, jitterSeconds, intervalMinutes == HourlyRotation,
                provider.Game.SupportsRuleSelection ? ruleSelection : null);
            if (announce) status = $"設定を保存しました · {players.Count} 人";
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            status = statusError = error.Message;
            return false;
        }
    }

    private void StartLeague()
    {
        if (players.FirstOrDefault(player => GetChoice(player).Priority != 0) is { } unconfirmed)
        {
            status = $"{unconfirmed.Player.Name} の {ProtocolLabel} を確認してください。";
            OpenEntries(players.IndexOf(unconfirmed));
            return;
        }
        if (!SaveSetup(announce: false)) return;
        var game = provider!;
        var rotatingHour = intervalMinutes == HourlyRotation;
        var reservation = new LeagueReservation(rotatingHour ? LeagueReservation.RotatingVersion : LeagueReservation.Version, Guid.NewGuid(), game.Executable,
            game.Game.GameKey, game.Game.DisplayName, players.Select(player => game.Game.SupportsRuleSelection
                ? ruleSelection.Apply(player.Player, reverse) : player.Player).ToArray(), reverse,
            rotatingHour ? LeagueHourRotation.Interval : TimeSpan.FromMinutes(intervalMinutes),
            TimeSpan.FromSeconds(jitterSeconds), DateTimeOffset.UtcNow, rotatingHour)
        {
            HourlyStartMinute = rotatingHour ? game.Game.HourlyStartMinute : null,
            HourlyWindowMinutes = rotatingHour
                ? game.Game.HourlyWindowMinutes ?? LocalLeagueGameDefinition.DefaultHourlyWindowMinutes : null,
        };
        try
        {
            LeagueEventStore.Save(reservation);
            reservationId = reservation.Id;
            archive = null;
            activeGame = -1;
            outcomes.Clear();
            refreshAt = DateTime.UtcNow.AddSeconds(1);
            status = "予約を保存しました。";
            LeagueScheduleWorker.EnsureStarted();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            status = statusError = error.Message;
        }
    }

    private void RefreshReservation(Guid id)
    {
        try
        {
            if (!LeagueEventStore.IsRequested(id))
            {
                reservationId = null;
                activeGame = -1;
                status = LeagueEventStore.IsExcluded(id) ? "予約をリストから除外しました。" : "予約を一時停止しました。";
                return;
            }
            if (LeagueEventStore.Status(id) is not { } state) return;

            archive = state.Archive;
            outcomes.Clear();
            foreach (var game in state.Results)
                if (game.Result.Outcome is { } outcome) outcomes[game.Number - 1] = outcome;
            var playing = state.Phase == LeagueEventPhase.Playing ? state.ActiveIndex : -1;
            if (playing >= 0 && playing != activeGame) fixturePage = playing / FixturePageSize;
            activeGame = playing;
            status = state.Phase switch
            {
                LeagueEventPhase.Error => state.Error ?? "対局に失敗しました。",
                LeagueEventPhase.Finished => $"リーグ完了 · {state.Completed} 局",
                LeagueEventPhase.Playing => $"対局中 {activeGame + 1} / {schedule.Length} · 完了 {state.Completed} 局",
                LeagueEventPhase.Waiting => $"待機中 · 次回 {state.NextAt?.ToLocalTime():MM/dd HH:mm:ss} · 完了 {state.Completed} 局",
                _ => $"予約済み · 完了 {state.Completed} 局",
            };
            if (state.Phase == LeagueEventPhase.Error) statusError = status;
            if (state.Phase == LeagueEventPhase.Finished) reservationId = null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            status = statusError = error.Message;
        }
    }

    private void StopLeague()
    {
        if (reservationId is not { } id) return;
        try
        {
            LeagueEventStore.Pause(id);
            RefreshReservation(id);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            status = statusError = error.Message;
        }
    }

    private void OpenArchive()
    {
        try { using var process = Process.Start(new ProcessStartInfo(archive!) { UseShellExecute = true }); }
        catch (Exception error) when (error is IOException or System.ComponentModel.Win32Exception) { status = statusError = error.Message; }
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(12, 18, 23));
        if (drawing is not { } draw) return;
        var mouse = draw.ToVirtualPoint(Mouse.GetState().Position);
        RefreshButtons();
        draw.Begin();
        draw.DrawBackground();
        draw.FillRectangle(new(138, 98, 1644, 914), new Color(19, 24, 31, 245));
        draw.DrawRectangle(new(138, 98, 1644, 914), 2, new Color(76, 107, 110));
        draw.DrawFittedText("ローカルリーグ設定", new(176, 122, 880, 60), Color.White, .76f);
        close.Draw(mouse, draw);
        create.Draw(mouse, draw);
        load.Draw(mouse, draw);
        if (provider is not null)
        {
            save.Draw(mouse, draw);
            if (provider.Game.SupportsRuleSelection) ruleButton.Draw(mouse, draw);
            if (providers.Length > GamePageSize)
            {
                gamePrev.Draw(mouse, draw);
                gameNext.Draw(mouse, draw);
                draw.DrawFittedText($"{gamePage + 1}/{PageCount(providers.Length, GamePageSize)}", new(844, 220, 72, 54), Muted, .34f);
            }
            for (var index = gamePage * GamePageSize; index < Math.Min(gameButtons.Length, (gamePage + 1) * GamePageSize); index++)
            {
                var button = gameButtons[index];
                var label = providers[index].Game.DisplayName;
                if (canvas!.CanDrawText(label)) button.Draw(mouse, draw);
                else
                {
                    button.Label = "";
                    button.Draw(mouse, draw);
                    button.Label = label;
                    draw.DrawDynamicText(label, new(button.Bounds.X + 10, button.Bounds.Y + 5,
                        button.Bounds.Width - 20, button.Bounds.Height - 10), Color.White, .46f);
                }
                if (provider == providers[index]) draw.FillRectangle(new(176 + index % GamePageSize * 196, 360, 172, 4), new Color(147, 244, 200));
            }
            pairing.Draw(mouse, draw);
            interval.Draw(mouse, draw);
            jitter.Draw(mouse, draw);
            DrawPlayers(draw, mouse);
            DrawFixtures(draw, mouse);
            folder.Draw(mouse, draw);
            start.Draw(mouse, draw);
            stop.Draw(mouse, draw);
        }
        draw.DrawDynamicText(status, new(176, 918, HasStatusError ? 640 : 916, 65),
            HasStatusError ? Color.Orange : new Color(178, 223, 212), .44f);
        if (HasStatusError) statusEditor.Draw(mouse, draw);
        if (intervalOpen)
        {
            draw.FillRectangle(new(1283, 356, 212, intervalChoices.Length * 46 + 2), new Color(19, 24, 31));
            for (var index = 0; index < intervalChoices.Length; index++)
            {
                intervalChoices[index].IsSelected = intervalMinutes == Intervals[index];
                intervalChoices[index].Draw(mouse, draw);
            }
        }
        if (rulesOpen) DrawRules(draw, mouse);
        if (picker != Picker.None) DrawPicker(draw, mouse);
        draw.End();
        base.Draw(gameTime);
    }

    private void DrawRules(KfwStationeryDrawingTools draw, Point mouse)
    {
        draw.FillRectangle(new(0, 0, draw.ScreenWidth, draw.ScreenHeight), new Color(0, 0, 0, 145));
        var box = new Rectangle(430, 240, 1060, 580);
        draw.FillRectangle(box, new Color(19, 24, 31));
        draw.DrawRectangle(box, 2, new Color(116, 145, 146));
        draw.DrawFittedText("対局ルール", new(470, 270, 980, 64), Color.White, .62f);
        for (var index = 0; index < RuleModes.Length; index++)
        {
            ruleModeButtons[index].IsSelected = ruleSelection.Mode == RuleModes[index];
            ruleModeButtons[index].Draw(mouse, draw);
        }
        draw.DrawFittedText("混合は固定とランダムを交互に実行。先後交換の２局には同じルールを使用。", new(470, 432, 980, 48), Muted, .39f);
        draw.DrawFittedText("ランダム時の持ち石", new(470, 480, 980, 38), Color.White, .43f);
        for (var index = 0; index < StockModes.Length; index++)
        {
            stockModeButtons[index].IsEnabled = ruleSelection.Mode != "fixed";
            stockModeButtons[index].IsSelected = ruleSelection.StockMode == StockModes[index];
            stockModeButtons[index].Draw(mouse, draw);
        }
        draw.DrawFittedText("横・縦とも5～13、整数10～30、割合25～75%。持ち石の合計は盤面積以下。", new(470, 602, 980, 48), Muted, .39f);
        rulesOk.Draw(mouse, draw);
    }

    private void DrawPlayers(KfwStationeryDrawingTools draw, Point mouse)
    {
        var box = new Rectangle(176, 389, 682, 502);
        draw.DrawVerticalResultSection(box, "PLAYERS", new Color(76, 91, 126));
        draw.DrawFittedText($"参加者 {players.Count} 人", new(198, 404, 460, 40), Muted, .46f);
        var scores = players.ToDictionary(player => player.Player.EntryId, _ => 0d);
        foreach (var (index, result) in outcomes)
        {
            var fixture = schedule[index];
            if (result != LeagueOutcome.SecondWin) scores[fixture.First.EntryId] += result == LeagueOutcome.Draw ? .5 : 1;
            if (result != LeagueOutcome.FirstWin) scores[fixture.Second.EntryId] += result == LeagueOutcome.Draw ? .5 : 1;
        }
        var visiblePlayers = outcomes.Count == 0 ? players.AsEnumerable()
            : players.OrderByDescending(player => scores[player.Player.EntryId]);
        foreach (var (candidate, slot) in visiblePlayers.Skip(playerPage * PlayerPageSize).Take(PlayerPageSize)
                     .Select((candidate, slot) => (candidate, slot)))
        {
            var row = new PlayerSelector(PlayerBounds(slot), (playerPage * PlayerPageSize + slot + 1).ToString(),
                candidate.Player.Name, Enabled: reservationId is null && outcomes.Count == 0, IsComputer: true);
            playerSelector.DrawEntryField(draw, row, mouse);
            if (outcomes.Count == 0)
            {
                var remove = RemoveButton(slot);
                remove.IsEnabled = reservationId is null;
                remove.Draw(mouse, draw);
            }
            else draw.DrawFittedText(scores[candidate.Player.EntryId].ToString("0.0"), new(778, row.Bounds.Y + 8, 67, 40), Color.White, .44f);
        }
        if (candidates.Length == 0)
            draw.DrawFittedText("この競技で使えるエントリーがありません。", new(198, 480, 630, 45), Muted, .41f);
        add.Draw(mouse, draw);
        playerPrev.Draw(mouse, draw);
        playerNext.Draw(mouse, draw);
        draw.DrawFittedText($"{playerPage + 1}/{PageCount(players.Count, PlayerPageSize)}", new(672, 826, 54, 45), Muted, .34f);
    }

    private void DrawFixtures(KfwStationeryDrawingTools draw, Point mouse)
    {
        draw.DrawVerticalResultSection(new(902, 389, 842, 502), "MATCHES", new Color(62, 112, 105));
        draw.DrawFittedText($"対局予定 {schedule.Length} 局", new(930, 404, 780, 40), Muted, .46f);
        var game = provider!.Game;
        for (var slot = 0; slot < FixturePageSize; slot++)
        {
            var index = fixturePage * FixturePageSize + slot;
            if (index >= schedule.Length) break;
            var fixture = schedule[index];
            var row = new Rectangle(930, 455 + slot * 51, 782, 45);
            draw.DrawDataRowFrame(row, active: index == activeGame);
            var result = outcomes.TryGetValue(index, out var outcome) ? outcome switch
            {
                LeagueOutcome.FirstWin => $" · {game.FirstPlayer}勝ち",
                LeagueOutcome.SecondWin => $" · {game.SecondPlayer}勝ち",
                _ => " · 引き分け",
            } : "";
            draw.DrawDynamicText($"{index + 1}. {game.FirstPlayer} {fixture.First.Name} — {game.SecondPlayer} {fixture.Second.Name}{result}",
                new(row.X + 12, row.Y + 4, row.Width - 24, row.Height - 8), Color.White, .43f);
        }
        fixturePrev.Draw(mouse, draw);
        fixtureNext.Draw(mouse, draw);
        draw.DrawFittedText($"{fixturePage + 1}/{PageCount(schedule.Length, FixturePageSize)}", new(1530, 826, 86, 45), Muted, .36f);
    }

    private void DrawPicker(KfwStationeryDrawingTools draw, Point mouse)
    {
        var box = entryScreen.DialogBounds;
        draw.FillRectangle(new(0, 0, draw.ScreenWidth, draw.ScreenHeight), new Color(0, 0, 0, 145));
        draw.FillRectangle(box, new Color(19, 24, 31, 250));
        draw.DrawRectangle(box, 2, new Color(116, 145, 146));
        draw.DrawFittedText(picker == Picker.Entry ? "SELECT ENTRY" : "保存したリーグ設定",
            new(box.X + 36, box.Y + 32, 860, 62), Color.White, .64f);
        draw.FillRectangle(entryScreen.EntryListBounds, new Color(15, 20, 26));
        draw.DrawRectangle(entryScreen.EntryListBounds, 1, new Color(67, 84, 92));
        if (picker == Picker.Entry)
        {
            var start = pickerPage * PickerPageSize;
            var cards = selectionChoices.Skip(start).Take(PickerPageSize).Select((choice, slot) =>
            {
                Color? statusColor = choice.Priority switch
                {
                    0 => null,
                    3 => MissingExecutable,
                    _ => UnconfirmedEntry,
                };
                return new EntryCardView(choice.Candidate.Player.Name, choice.Status, true, start + slot == pickerSelection, statusColor);
            }).ToArray();
            SelectEntryPresenter.DrawEntryCards(draw, entryScreen, cards, mouse);
        }
        else
        {
            for (var slot = 0; slot < PickerPageSize; slot++)
            {
                var index = pickerPage * PickerPageSize + slot;
                if (index >= PickerCount) break;
                var row = entryScreen.GetEntryItemBounds(slot);
                var saved = savedSetups[index];
                var label = providers.FirstOrDefault(item => item.Game.GameKey == saved.Game)?.Game.DisplayName ?? saved.Game;
                draw.DrawDataRowFrame(row, active: index == pickerSelection, hovered: row.Contains(mouse));
                draw.DrawDynamicText($"{label} · {saved.SavedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}",
                    new(row.X + 16, row.Y + 6, row.Width - 32, 31), Color.White, .46f);
                draw.DrawFittedText($"{saved.EntryIds.Length} 人 · {(saved.Reverse ? "先後を入れ替えて各組２局" : "各組１局")}",
                    new(row.X + 16, row.Y + 39, row.Width - 32, 26), Muted, .36f);
            }
        }
        if (picker == Picker.Setup && PickerCount == 0)
            draw.DrawFittedText("保存した設定はありません。", new(278, 300, 600, 54), Muted, .44f);
        if (picker == Picker.Setup && pickerSelection >= 0)
        {
            var saved = savedSetups[pickerSelection];
            var y = 290;
            var names = request.Entries.ToDictionary(entry => entry.Id, entry => entry.Name);
            foreach (var id in saved.EntryIds.Take(8))
            {
                draw.DrawDynamicText(names.GetValueOrDefault(id, "現在使えないエントリー"),
                    new(1000, y, 620, 40), Color.White, .44f);
                y += 50;
            }
            if (saved.EntryIds.Length > 8)
                draw.DrawFittedText($"他 {saved.EntryIds.Length - 8} 人", new(1000, y, 620, 40), Muted, .4f);
        }
        var selectedEntry = picker == Picker.Entry && pickerSelection >= 0 ? selectionChoices[pickerSelection] : null;
        if (selectedEntry is not null)
        {
            draw.DrawDynamicText(selectedEntry.Candidate.Engine.Name, new(1000, 290, 620, 48), Color.White, .46f);
            draw.DrawDynamicText(protocolMessage ?? selectedEntry.Status, new(1000, 354, HasProtocolError ? 365 : 620, 80),
                HasProtocolError ? Color.Orange : Muted, .4f);
            if (HasProtocolError) protocolErrorEditor.Draw(mouse, draw);
        }
        if (picker == Picker.Entry)
        {
            var batch = protocolBatch;
            entryScreen.CheckProtocolButton.Label = IsChecking ? "確認中…" : "プロトコル再確認";
            entryScreen.CheckProtocolButton.IsEnabled = !IsChecking && selectedEntry?.Fingerprint is not null;
            batchCheck.Label = batch is null ? "一括確認" : "停止";
            batchCheck.IsEnabled = batch is null ? !IsChecking && selectionChoices.Any(choice => choice.Fingerprint is not null) : !batch.Stopping;
            skipCheck.IsEnabled = batch is { Stopping: false } && protocolCheck?.Cancellation.IsCancellationRequested == false;
            entryScreen.CheckProtocolButton.Draw(mouse, draw);
            batchCheck.Draw(mouse, draw);
            if (batch is not null) skipCheck.Draw(mouse, draw);
            var progress = batch is null ? batchSummary : batch.Stopping ? "停止中…" :
                $"確認中 {batch.Started} / {batch.Candidates.Length}";
            if (progress is not null)
                draw.DrawFittedText(progress, new(1000, 454, 640, 48), Muted, .45f);
        }
        entryScreen.SelectButton.IsEnabled = !IsChecking && pickerSelection >= 0 &&
            (picker == Picker.Setup || selectedEntry?.Priority == 0);
        entryScreen.SelectButton.Label = picker == Picker.Setup ? "OPEN" : "SELECT";
        entryScreen.PreviousButton.IsEnabled = !IsChecking && pickerPage > 0;
        entryScreen.NextButton.IsEnabled = !IsChecking && pickerPage + 1 < PageCount(PickerCount, PickerPageSize);
        entryScreen.SelectButton.Draw(mouse, draw);
        entryScreen.CancelButton.Draw(mouse, draw);
        entryScreen.PreviousButton.Draw(mouse, draw);
        entryScreen.NextButton.Draw(mouse, draw);
        draw.DrawFittedText($"{pickerPage + 1}/{PageCount(PickerCount, PickerPageSize)}",
            entryScreen.PageNumberBounds, Muted, .36f);
    }

    private static int PageCount(int count, int size) => Math.Max(1, (count + size - 1) / size);
}
