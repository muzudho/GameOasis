namespace KifuwarabeGo2026.GameOasis.Gui;

using global::GameOasis.Shared.LocalApplications;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal sealed class LeagueApplicationLifecycle : IApplicationLifecycleParticipant
{
    private readonly HashSet<Guid> _cancelled = [];
    private DateTimeOffset _nextStartAttempt;
    private System.Threading.Tasks.Task? _workerStart;

    private static string? Remaining(Guid id, LeagueEventStatus? state)
    {
        if (state?.Phase != LeagueEventPhase.Playing) return null;
        try
        {
            if (state.ActiveProgressPath is { } path && Path.GetDirectoryName(Path.GetFullPath(path)) == Path.GetFullPath(LeagueEventStore.DirectoryPath) &&
                Path.GetFileName(path).StartsWith(id.ToString("N") + "-", StringComparison.Ordinal) && path.EndsWith(".match.json.progress.json", StringComparison.Ordinal))
            {
                var progress = LocalLeague.Read<LeagueGameProgress>(path);
                static string Format(double? value) => value is >= 0 && double.IsFinite(value.Value)
                    ? $"{(int)TimeSpan.FromSeconds(value.Value).TotalMinutes}:{TimeSpan.FromSeconds(value.Value).Seconds:00}" : "--:--";
                if (progress.FirstRemainingSeconds.HasValue || progress.SecondRemainingSeconds.HasValue)
                    return $"持ち時間 {Format(progress.FirstRemainingSeconds)} / {Format(progress.SecondRemainingSeconds)}";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException or OverflowException) { }
        return "残り時間：取得できません";
    }

    public IReadOnlyList<ApplicationLifecycleActivity> ActiveActivities() => LeagueEventStore.Listed()
        .Where(row => row.IsActive && !LeagueEventStore.IsSystemSuspended(row.Reservation.Id))
        .Select(row =>
        {
            var schedule = LocalLeague.RoundRobin(row.Reservation.Players, row.Reservation.Reverse).ToArray();
            var playing = row.Status?.Phase == LeagueEventPhase.Playing;
            var match = playing && row.Status!.ActiveIndex >= 0 && row.Status.ActiveIndex < schedule.Length ? schedule[row.Status.ActiveIndex] : null;
            return new ApplicationLifecycleActivity(new(row.Reservation.Id.ToString("N"), row.Reservation.Game + " / ローカルリーグ", new Dictionary<string, string>())
                { Description = $"{row.Reservation.Players.Length} エントリー / {row.Reservation.Id.ToString("N")[..8]}" },
                match is null ? "次局待ち" : match.First.Name + " vs " + match.Second.Name, playing, playing, Remaining(row.Reservation.Id, row.Status), "対局を破棄",
                playing ? ((row.Status!.Completed + row.Status.Discarded).ToString()) : null);
        }).ToArray();

    public void BeginShutdown(ApplicationLifecycleActivity activity, ApplicationShutdownChoice choice)
    {
        var id = Guid.ParseExact(activity.Target.Id, "N");
        var state = LeagueEventStore.Status(id);
        var discard = choice == ApplicationShutdownChoice.Discard && state?.Phase == LeagueEventPhase.Playing &&
            (state.Completed + state.Discarded).ToString() == activity.MatchId;
        LeagueEventStore.SystemSuspend(id, discard);
    }

    public ApplicationLifecycleProgress ShutdownProgress(string id)
    {
        var key = Guid.ParseExact(id, "N");
        if (!LeagueEventStore.Exists(key) || LeagueEventStore.IsLifecycleAcknowledged(key, "suspended") || !LeagueScheduleWorker.IsRunning())
            return new(ApplicationLifecyclePhase.Complete, "終了しました");
        return new(ApplicationLifecyclePhase.Pending, "終局・停止待ち",
            Remaining(key, LeagueEventStore.Status(key)));
    }

    public void BeginResume(ApplicationResumeTarget target)
    {
        var id = Guid.ParseExact(target.Id, "N");
        if (!LeagueEventStore.Listed().Any(row => row.Reservation.Id == id && !row.IsPaused && !row.IsTerminal))
            throw new InvalidOperationException("有効なリーグ予約がありません。");
        // If a preceding attempt already resumed this league, keep the scheduler's running acknowledgment.
        if (LeagueEventStore.IsSystemSuspended(id) || LeagueEventStore.IsSystemDiscardRequested(id))
            LeagueEventStore.SystemResume(id);
        StartWorker();
    }

    private void StartWorker()
    {
        if (_workerStart is { IsCompleted: false }) return;
        if (DateTimeOffset.UtcNow < _nextStartAttempt) return;
        _nextStartAttempt = DateTimeOffset.UtcNow.AddSeconds(10);
        // Process.Start may wait for antivirus inspection. Keep the lobby responsive.
        _workerStart = System.Threading.Tasks.Task.Run(LeagueScheduleWorker.EnsureStarted);
    }

    public ApplicationLifecycleProgress ResumeProgress(string id)
    {
        var key = Guid.ParseExact(id, "N");
        if (_cancelled.Contains(key))
            return ShutdownProgress(id).Phase == ApplicationLifecyclePhase.Complete
                ? new(ApplicationLifecyclePhase.Cancelled, "中断しました") : new(ApplicationLifecyclePhase.Pending, "停止待ち");
        if (!LeagueEventStore.Exists(key)) return new(ApplicationLifecyclePhase.Failed, "リーグ予約が見つかりません");
        if (LeagueEventStore.Status(key) is { Phase: LeagueEventPhase.Error } failed)
            return new(ApplicationLifecyclePhase.Failed, failed.Error ?? "リーグ予約を再開できませんでした");
        if (LeagueEventStore.IsLifecycleAcknowledged(key, "running") && LeagueScheduleWorker.IsRunning())
            return new(ApplicationLifecyclePhase.Complete, "再開しました");
        if (_workerStart is { IsFaulted: true }) return new(ApplicationLifecyclePhase.Failed, "イベントスケジュールを起動できませんでした。");
        if (!LeagueScheduleWorker.IsRunning()) StartWorker();
        return new(ApplicationLifecyclePhase.Pending, "イベントスケジュールの起動待ち");
    }

    public void CancelResume(string id)
    {
        var key = Guid.ParseExact(id, "N");
        _cancelled.Add(key);
        if (!LeagueEventStore.Exists(key)) return;
        LeagueEventStore.Pause(key);
        LeagueEventStore.SystemSuspend(key, discard: true);
    }
}
