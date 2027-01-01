namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Connections;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StationeryUI.MonoGame.Controls.Button;

public partial class Game1
{
    private const string LeagueParticipantId = "game-oasis.local-league";
    private const string LegacyParticipantId = "game-oasis.legacy-connections";
    private const int LifecyclePageSize = 5;
    private enum LifecycleView { None, ConfirmShutdown, ShuttingDown, Resuming }
    private sealed class LifecycleRow(string participant, ApplicationLifecycleActivity activity)
    {
        public string Participant { get; } = participant;
        public ApplicationLifecycleActivity Activity { get; set; } = activity;
        public ApplicationShutdownChoice Choice { get; set; }
        public ApplicationLifecycleProgress Progress { get; set; } = new(ApplicationLifecyclePhase.Pending, "");
        public bool Started { get; set; }
        public bool CancelRequested { get; set; }
        public DateTimeOffset? ResumeRetryDeadline { get; set; }
        public DateTimeOffset ResumeRetryAt { get; set; }
        public ApplicationResumeItem ResumeItem => new(Participant, Activity.Target);
    }

    private readonly IApplicationLifecycleParticipant? _leagueLifecycle;
    private readonly ApplicationResumeStore _applicationResumeStore = new(LobbyDataDirectory.Root);
    private FileStream? _applicationResumeLease;
    private bool _applicationLifecycleInitialized;
    private bool _allowApplicationExit;
    private bool _restartRequested;
    public bool RestartAfterExit => _restartRequested && _allowApplicationExit;
    private LifecycleView _lifecycleView;
    private readonly List<LifecycleRow> _lifecycleRows = [];
    private readonly Dictionary<string, Task<bool>> _legacyStopTasks = new(StringComparer.Ordinal);
    private ApplicationResumeItem[] _shutdownResumeItems = [];
    private readonly Dictionary<(string Participant, string Id), ApplicationResumeItem> _rememberedConfigurations = new();
    private int _lifecyclePage;
    private DateTimeOffset _nextLifecycleRefresh;
    private string _lifecycleMessage = "";
    private DateTimeOffset _nextJournalRetry;
    private readonly Button _lifecycleConfirm = new(new Rectangle(1370, 900, 350, 58), "終了を確定", .45f);
    private readonly Button _lifecycleBack = new(new Rectangle(180, 900, 250, 58), "戻る", .43f);
    private readonly Button _lifecyclePrevious = new(new Rectangle(740, 900, 155, 58), "PREV", .37f);
    private readonly Button _lifecycleNext = new(new Rectangle(1010, 900, 155, 58), "NEXT", .37f);

    private IApplicationLifecycleParticipant? LifecycleParticipant(string id) => id == LeagueParticipantId
        ? _leagueLifecycle : _connectorModules.GetValueOrDefault(id) as IApplicationLifecycleParticipant;

    private void InitializeApplicationLifecycle()
    {
        if (_applicationLifecycleInitialized) return;
        _applicationLifecycleInitialized = true;
        try
        {
            _applicationResumeLease = _applicationResumeStore.TryAcquire();
            if (_applicationResumeLease is null) return;
            var document = _applicationResumeStore.Read();
            if (document is not { Ready: true } || document.Items.Length == 0) return;
            _applicationResumeStore.Write(false, document.Items);
            foreach (var item in document.Items)
            {
                _rememberedConfigurations[(item.ParticipantId, item.Target.Id)] = item with { AutoResume = false };
                if (item.AutoResume) continue;
                try { LifecycleParticipant(item.ParticipantId)?.RestoreConfiguration(item.Target); }
                catch (Exception error) when (error is not OutOfMemoryException)
                { GuiOperationLog.App("Application configuration restore failed", $"participant={item.ParticipantId}; id={item.Target.Id}; error={error.GetType().Name}"); }
            }
            _lifecycleRows.AddRange(document.Items.Where(item => item.AutoResume).Select(item => new LifecycleRow(item.ParticipantId,
                new(item.Target, "", false, false))));
            if (_lifecycleRows.Count == 0) return;
            _lifecycleView = LifecycleView.Resuming;
            GuiOperationLog.App("Application resume started", $"items={_lifecycleRows.Count}");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ApplicationErrorLog.Write("APPLICATION LIFECYCLE", "Could not read the restart journal.", error);
            ShowMessage("再開情報を読み込めませんでした。", "再開");
        }
    }

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        InitializeApplicationLifecycle();
        if (!_allowApplicationExit)
        {
            args.Cancel = true;
            if (_lifecycleView == LifecycleView.None)
                PrepareApplicationShutdown();
        }
        base.OnExiting(sender, args);
    }

    private List<LifecycleRow> ReadLifecycleActivities()
    {
        var rows = new List<LifecycleRow>();
        foreach (var (id, module) in _connectorModules)
            if (module is IApplicationLifecycleParticipant participant)
                rows.AddRange(participant.ActiveActivities().Select(activity => new LifecycleRow(id, activity)));
        if (_leagueLifecycle is not null && _applicationResumeLease is not null)
            rows.AddRange(_leagueLifecycle.ActiveActivities().Select(activity => new LifecycleRow(LeagueParticipantId, activity)));
        var registered = rows.Where(row => row.Participant != LeagueParticipantId).Select(row => row.Activity.Target.Id).ToHashSet();
        foreach (var connection in _remoteConnections.Snapshots().Where(row => row.Activity.IsRunning && !registered.Contains(row.Id)))
            rows.Add(new(LegacyParticipantId, new(new(connection.Id, connection.Info.Game + " / " + connection.Info.Connector,
                new Dictionary<string, string>()), connection.Info.Entry + " / " + connection.Info.Destination,
                connection.Activity.Phase == RemoteConnectionPhase.Playing, false)));
        return rows;
    }

    private void PrepareApplicationShutdown(bool restart = false)
    {
        _lifecycleRows.Clear();
        _legacyStopTasks.Clear();
        try { _lifecycleRows.AddRange(ReadLifecycleActivities()); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            ShowMessage("終了準備を開始できませんでした。" + error.Message, "終了");
            return;
        }
        _lifecyclePage = 0;
        _lifecycleMessage = "";
        _nextJournalRetry = default;
        _restartRequested = restart;
        _lifecycleConfirm.Label = restart ? "再起動を確定" : "終了を確定";
        _lifecycleView = LifecycleView.ConfirmShutdown;
        if (_lifecycleRows.All(row => !row.Activity.IsPlaying)) ConfirmApplicationShutdown();
    }

    private void RefreshShutdownChoices()
    {
        var previous = _lifecycleRows.ToDictionary(row => (row.Participant, row.Activity.Target.Id));
        _lifecycleRows.Clear();
        foreach (var row in ReadLifecycleActivities())
        {
            if (previous.TryGetValue((row.Participant, row.Activity.Target.Id), out var old) &&
                old.Activity.MatchId == row.Activity.MatchId && row.Activity.CanDiscard)
                row.Choice = old.Choice;
            _lifecycleRows.Add(row);
        }
    }

    private void ConfirmApplicationShutdown()
    {
        if (_lifecycleRows.Any(row => row.Activity.IsPlaying && !row.Activity.CanWait && row.Choice != ApplicationShutdownChoice.Discard))
        {
            _lifecycleMessage = "人間の操作が必要な対局は棄権するか、ロビーに戻って終局してください。";
            return;
        }
        try
        {
            foreach (var (participantId, module) in _connectorModules)
                if (module is IApplicationLifecycleParticipant participant)
                    foreach (var target in participant.Configurations())
                        _rememberedConfigurations[(participantId, target.Id)] = new(participantId, target) { AutoResume = false };
            var resumeItems = new Dictionary<(string Participant, string Id), ApplicationResumeItem>(_rememberedConfigurations);
            foreach (var row in _lifecycleRows) resumeItems[(row.Participant, row.Activity.Target.Id)] = row.ResumeItem;
            _shutdownResumeItems = resumeItems.Values.ToArray();
            if (_applicationResumeLease is not null) _applicationResumeStore.Write(false, _shutdownResumeItems);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _lifecycleMessage = "再開情報を保存できませんでした。";
            ApplicationErrorLog.Write("APPLICATION LIFECYCLE", _lifecycleMessage, error);
            return;
        }
        _lifecycleView = LifecycleView.ShuttingDown;
        _lifecyclePage = 0;
        _lifecycleMessage = "";
        foreach (var row in _lifecycleRows)
        {
            try
            {
                LifecycleParticipant(row.Participant)?.BeginShutdown(row.Activity, row.Choice);
                row.Progress = new(ApplicationLifecyclePhase.Pending, "終了待ち", row.Activity.RemainingTime);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            { LifecycleFailure(row, error); }
        }
        GuiOperationLog.App("Application shutdown started", $"items={_lifecycleRows.Count}");
    }

    private void LifecycleFailure(LifecycleRow row, Exception error)
    {
        row.Progress = new(ApplicationLifecyclePhase.Failed, error.Message);
        GuiOperationLog.App("Application lifecycle failed", $"participant={row.Participant}; id={row.Activity.Target.Id}; error={error.GetType().Name}");
    }

    private ApplicationLifecycleProgress LegacyShutdownProgress(string id)
    {
        var snapshot = _remoteConnections.Snapshots().FirstOrDefault(row => row.Id == id);
        if (snapshot is null || !snapshot.Activity.IsRunning) return new(ApplicationLifecyclePhase.Complete, "終了しました");
        if (snapshot.Activity.Phase == RemoteConnectionPhase.Playing) return new(ApplicationLifecyclePhase.Pending, "終局待ち");
        if (!_legacyStopTasks.TryGetValue(id, out var task))
            _legacyStopTasks[id] = task = _remoteConnections.StopAsync(id, snapshot.RunId);
        return task is { IsCompletedSuccessfully: true } && !task.Result
            ? new(ApplicationLifecyclePhase.Failed, "切断できませんでした") : new(ApplicationLifecyclePhase.Pending, "切断中");
    }

    private void AdvanceApplicationLifecycle()
    {
        if (_lifecycleView == LifecycleView.ConfirmShutdown)
        {
            if (DateTimeOffset.UtcNow < _nextLifecycleRefresh) return;
            _nextLifecycleRefresh = DateTimeOffset.UtcNow.AddMilliseconds(500);
            try { RefreshShutdownChoices(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            { _lifecycleMessage = "対局一覧を取得できませんでした。"; }
            return;
        }
        if (_lifecycleView is not (LifecycleView.ShuttingDown or LifecycleView.Resuming)) return;
        foreach (var row in _lifecycleRows.ToArray())
        {
            var participant = LifecycleParticipant(row.Participant);
            var id = row.Activity.Target.Id;
            if (_lifecycleView == LifecycleView.Resuming && !row.CancelRequested &&
                DateTimeOffset.UtcNow < row.ResumeRetryAt) continue;
            try
            {
                if (_lifecycleView == LifecycleView.ShuttingDown)
                {
                    if (row.Progress.Phase != ApplicationLifecyclePhase.Failed)
                        row.Progress = participant?.ShutdownProgress(id) ?? LegacyShutdownProgress(id);
                }
                else if (row.CancelRequested && !row.Started)
                    row.Progress = new(ApplicationLifecyclePhase.Cancelled, "中断しました");
                else if (participant is null)
                    row.Progress = new(ApplicationLifecyclePhase.Failed, "再開機能に対応するコネクターがありません");
                else if (!row.Started && row.Progress.Phase != ApplicationLifecyclePhase.Failed)
                {
                    participant.BeginResume(row.Activity.Target);
                    row.Started = true;
                    row.Progress = new(ApplicationLifecyclePhase.Pending, "再開中");
                }
                else if (row.Progress.Phase != ApplicationLifecyclePhase.Failed || row.CancelRequested)
                    row.Progress = participant.ResumeProgress(id);

                row.ResumeRetryDeadline = null;
                row.ResumeRetryAt = default;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                if (_lifecycleView == LifecycleView.Resuming && row.Participant == LeagueParticipantId &&
                    !row.CancelRequested && error is IOException or UnauthorizedAccessException)
                {
                    var now = DateTimeOffset.UtcNow;
                    row.ResumeRetryDeadline ??= now.AddSeconds(10);
                    if (now < row.ResumeRetryDeadline)
                    {
                        row.ResumeRetryAt = now.AddMilliseconds(500);
                        row.Progress = new(ApplicationLifecyclePhase.Pending, "予約ファイルの再確認待ち");
                        continue;
                    }
                }
                LifecycleFailure(row, error);
            }

            if (row.Progress.Phase is ApplicationLifecyclePhase.Complete or ApplicationLifecyclePhase.Cancelled)
            {
                GuiOperationLog.App("Application lifecycle item completed", $"participant={row.Participant}; id={id}; result={row.Progress.Phase}; status={row.Progress.Message}");
                _lifecycleRows.Remove(row);
            }
        }
        if (_lifecycleRows.Count != 0) return;
        if (DateTimeOffset.UtcNow < _nextJournalRetry) return;
        try
        {
            if (_lifecycleView == LifecycleView.ShuttingDown)
            {
                if (_applicationResumeLease is not null) _applicationResumeStore.Write(true, _shutdownResumeItems);
                _allowApplicationExit = true;
                Exit();
            }
            else
            {
                _applicationResumeStore.Write(false, _rememberedConfigurations.Values);
                _lifecycleView = LifecycleView.None;
                _lobbyInput.OpenHome();
                GuiOperationLog.App("Application resume finished");
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _lifecycleMessage = "再開情報を保存できませんでした。";
            ApplicationErrorLog.Write("APPLICATION LIFECYCLE", _lifecycleMessage, error);
            if (_lifecycleView == LifecycleView.Resuming) _lifecycleView = LifecycleView.None;
            else _nextJournalRetry = DateTimeOffset.UtcNow.AddSeconds(2);
        }
    }

    private void CancelLifecycleResume(LifecycleRow row)
    {
        try
        {
            row.CancelRequested = true;
            var participant = LifecycleParticipant(row.Participant);
            if (participant is null || !row.Started)
            {
                row.Progress = new(ApplicationLifecyclePhase.Cancelled, "中断しました");
                _lifecycleRows.Remove(row);
                GuiOperationLog.App("Application resume cancelled", $"participant={row.Participant}; id={row.Activity.Target.Id}");
            }
            else participant.CancelResume(row.Activity.Target.Id);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        { row.CancelRequested = false; LifecycleFailure(row, error); }
    }

    private Rectangle LifecycleRowBounds(int slot) => new(180, 250 + slot * 118, 1540, 106);
    private int LifecyclePages => Math.Max(1, (_lifecycleRows.Count + LifecyclePageSize - 1) / LifecyclePageSize);
    private Button LifecycleWaitButton(int slot) => new(new Rectangle(1170, LifecycleRowBounds(slot).Y + 24, 260, 55), "終局を待つ", .37f);
    private Button LifecycleDiscardButton(int slot, LifecycleRow row) => new(new Rectangle(1440, LifecycleRowBounds(slot).Y + 24, 260, 55), row.Activity.DiscardLabel ?? "棄権", .37f);
    private Button LifecycleCancelButton(int slot) => new(new Rectangle(1470, LifecycleRowBounds(slot).Y + 24, 225, 55), "中断", .43f);
    private Button LifecycleErrorEditorButton(int slot) => new(new Rectangle(1190, LifecycleRowBounds(slot).Y + 24, 260, 55), "エディターで開く", .38f);
    private readonly Button _lifecycleMessageEditorButton = new(new Rectangle(1440, 844, 260, 42), "エディターで開く", .36f);

    private bool UpdateLifecycleView(MouseState mouse, bool acceptsInput)
    {
        InitializeApplicationLifecycle();
        if (_lifecycleView == LifecycleView.None) return false;
        AdvanceApplicationLifecycle();
        _lifecyclePage = Math.Clamp(_lifecyclePage, 0, LifecyclePages - 1);
        if (acceptsInput && _previousMouse.LeftButton == ButtonState.Released && mouse.LeftButton == ButtonState.Pressed && _presentationServices is not null)
        {
            var point = _presentationServices.Stationery.ToVirtualPoint(mouse.Position);
            if (_lifecyclePage > 0 && _lifecyclePrevious.Bounds.Contains(point)) _lifecyclePage--;
            else if (_lifecyclePage + 1 < LifecyclePages && _lifecycleNext.Bounds.Contains(point)) _lifecyclePage++;
            else if (!string.IsNullOrEmpty(_lifecycleMessage) && _lifecycleMessageEditorButton.Bounds.Contains(point))
                OpenMessageInEditor("再開・終了処理", _lifecycleMessage);
            else if (_lifecycleBack.Bounds.Contains(point) &&
                (_lifecycleView == LifecycleView.ConfirmShutdown ||
                 _lifecycleView == LifecycleView.ShuttingDown && (_lifecycleRows.Any(row => row.Progress.Phase == ApplicationLifecyclePhase.Failed) || !string.IsNullOrEmpty(_lifecycleMessage))))
            {
                _restartRequested = false;
                _lifecycleView = LifecycleView.None;
            }
            else if (_lifecycleView == LifecycleView.ConfirmShutdown && _lifecycleConfirm.Bounds.Contains(point)) ConfirmApplicationShutdown();
            else
            {
                var page = _lifecycleRows.Skip(_lifecyclePage * LifecyclePageSize).Take(LifecyclePageSize).ToArray();
                for (var slot = 0; slot < page.Length; slot++)
                {
                    var row = page[slot];
                    if (row.Progress.Phase == ApplicationLifecyclePhase.Failed && LifecycleErrorEditorButton(slot).Bounds.Contains(point))
                    {
                        OpenMessageInEditor(row.Activity.Target.Title, row.Progress.Message);
                        break;
                    }
                    if (_lifecycleView == LifecycleView.ConfirmShutdown && row.Activity.IsPlaying)
                    {
                        if (row.Activity.CanWait && LifecycleWaitButton(slot).Bounds.Contains(point)) row.Choice = ApplicationShutdownChoice.Wait;
                    if (row.Activity.CanDiscard && LifecycleDiscardButton(slot, row).Bounds.Contains(point)) row.Choice = ApplicationShutdownChoice.Discard;
                    }
                    else if (_lifecycleView == LifecycleView.Resuming && !row.CancelRequested && LifecycleCancelButton(slot).Bounds.Contains(point)) CancelLifecycleResume(row);
                }
            }
        }
        _previousMouse = mouse;
        return true;
    }

    private bool DrawLifecycleView(Point physicalMouse)
    {
        if (_lifecycleView == LifecycleView.None || _presentationServices is null) return false;
        var draw = _presentationServices.Stationery;
        var mouse = draw.ToVirtualPoint(physicalMouse);
        draw.Begin(); draw.DrawBackground();
        draw.FillRectangle(new Rectangle(140, 90, 1620, 900), new Color(21, 25, 32, 250));
        var title = _lifecycleView switch
        {
            LifecycleView.Resuming => "再開進捗",
            LifecycleView.ConfirmShutdown => _restartRequested ? "再起動準備" : "終了準備",
            _ => _restartRequested ? "再起動待ち" : "終了待機",
        };
        draw.DrawDynamicText(title, new Rectangle(180, 125, 1500, 65), Color.White, .72f);
        var count = _lifecycleView == LifecycleView.ConfirmShutdown ? $"進行中の対局が {_lifecycleRows.Count(row => row.Activity.IsPlaying)} 件あります。" : $"残り {_lifecycleRows.Count} 件";
        draw.DrawDynamicText(count, new Rectangle(180, 195, 1500, 42), new Color(147, 244, 200), .42f);
        var page = _lifecycleRows.Skip(_lifecyclePage * LifecyclePageSize).Take(LifecyclePageSize).ToArray();
        for (var slot = 0; slot < page.Length; slot++)
        {
            var row = page[slot]; var box = LifecycleRowBounds(slot);
            draw.FillRectangle(box, new Color(30, 42, 49));
            draw.DrawDynamicText(row.Activity.Target.Title, new Rectangle(box.X + 16, box.Y + 8, 950, 38), Color.White, .45f);
            var detail = _lifecycleView switch
            {
                LifecycleView.ConfirmShutdown => row.Activity.Detail,
                LifecycleView.ShuttingDown => row.Activity.Detail + " / " + row.Progress.Message,
                _ => string.IsNullOrEmpty(row.Activity.Target.Description) ? row.Progress.Message : row.Activity.Target.Description + " / " + row.Progress.Message,
            };
            var remaining = _lifecycleView == LifecycleView.ConfirmShutdown ? row.Activity.RemainingTime : row.Progress.RemainingTime;
            draw.DrawDynamicText(detail + (string.IsNullOrEmpty(remaining) ? "" : "   " + remaining), new Rectangle(box.X + 16, box.Y + 52, 970, 42),
                row.Progress.Phase == ApplicationLifecyclePhase.Failed ? new Color(255, 145, 130) : new Color(185, 207, 208), .34f);
            if (row.Progress.Phase == ApplicationLifecyclePhase.Failed)
                LifecycleErrorEditorButton(slot).Draw(mouse, draw);
            if (_lifecycleView == LifecycleView.ConfirmShutdown && row.Activity.IsPlaying)
            {
                var wait = LifecycleWaitButton(slot); wait.IsEnabled = row.Activity.CanWait; wait.IsSelected = row.Choice == ApplicationShutdownChoice.Wait; wait.Draw(mouse, draw);
                var discard = LifecycleDiscardButton(slot, row); discard.IsEnabled = row.Activity.CanDiscard; discard.IsSelected = row.Choice == ApplicationShutdownChoice.Discard; discard.Draw(mouse, draw);
            }
            else if (_lifecycleView == LifecycleView.Resuming)
            { var cancel = LifecycleCancelButton(slot); cancel.IsEnabled = !row.CancelRequested; cancel.Draw(mouse, draw); }
        }
        _lifecyclePrevious.IsEnabled = _lifecyclePage > 0; _lifecycleNext.IsEnabled = _lifecyclePage + 1 < LifecyclePages;
        _lifecyclePrevious.Draw(mouse, draw); _lifecycleNext.Draw(mouse, draw);
        draw.DrawDynamicText($"{_lifecyclePage + 1} / {LifecyclePages}", new Rectangle(905, 910, 100, 40), Color.White, .35f);
        var editorFailedHere = _editorOpenError is not null &&
            (_editorErrorMessage == _lifecycleMessage || page.Any(row => row.Progress.Message == _editorErrorMessage));
        draw.DrawDynamicText(editorFailedHere ? _editorOpenError! : _lifecycleMessage, new Rectangle(180, 858, 1235, 32), new Color(255, 175, 125), .34f);
        if (!string.IsNullOrEmpty(_lifecycleMessage)) _lifecycleMessageEditorButton.Draw(mouse, draw);
        if (_lifecycleView == LifecycleView.ConfirmShutdown) { _lifecycleBack.Draw(mouse, draw); _lifecycleConfirm.Draw(mouse, draw); }
        else if (_lifecycleView == LifecycleView.ShuttingDown && (_lifecycleRows.Any(row => row.Progress.Phase == ApplicationLifecyclePhase.Failed) || !string.IsNullOrEmpty(_lifecycleMessage))) _lifecycleBack.Draw(mouse, draw);
        draw.End(); return true;
    }
}
