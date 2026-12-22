namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;

internal enum LeagueEventPhase { Queued, Waiting, Playing, Error, Finished }

internal sealed record LeagueReservation(int SchemaVersion, Guid Id, string Executable, string GameKey, string Game,
    LeaguePlayer[] Players, bool Reverse, TimeSpan Interval, TimeSpan Jitter, DateTimeOffset CreatedAt, bool RotatingHour = false)
{
    internal const int Version = 1;
    internal const int RotatingVersion = 2;
    public int? HourlyStartMinute { get; init; }
    public int? HourlyWindowMinutes { get; init; }
}

internal sealed record LeagueCompletedGame(int Number, LeagueGameResult Result);
internal sealed record LeagueResume(Guid Id, DateTimeOffset RequestedAt, int? FirstDelayMinutes, int? IntervalMinutes);

internal sealed record LeagueRepetition(DateTimeOffset ConfiguredAt, int DelayMinutes);
internal sealed record LeagueEventStatus(DateTimeOffset Slot, DateTimeOffset? NextAt, LeagueEventPhase Phase,
    long Completed, int ActiveIndex, string? Archive, LeagueCompletedGame[] Results, string? Error = null, Guid? ResumeId = null,
    long Discarded = 0, string? LastFileIssue = null, DateTimeOffset? RoundEndedAt = null)
{
    public string? ActiveProgressPath { get; init; }
}

internal sealed record LeagueEventRow(LeagueReservation Reservation, LeagueEventStatus? Status, bool IsPaused, LeagueResume? Resume,
    LeagueRepetition? Repetition = null, bool SystemSuspended = false)
{
    internal bool IsTerminal => Status?.Phase == LeagueEventPhase.Error ||
        Status?.Phase == LeagueEventPhase.Finished && Repetition is null;
    internal bool IsActive => !IsPaused && !SystemSuspended && !IsTerminal;
    internal bool CanResume => (IsPaused || SystemSuspended) && !IsTerminal;
}

internal static class LeagueEventStore
{
    internal static string DirectoryPath => Path.Combine(LobbyDataDirectory.Root, "LocalApplications", "LeagueEvents");
    internal static string LeasePath => Path.Combine(DirectoryPath, "scheduler.lock");
    private static string ReservationPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".reservation.json");
    private static string StatusPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".status.json");
    private static string StopPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".stop");
    private static string ExclusionPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".excluded");
    private static string ResumePath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".resume.json");
    private static string RepetitionPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".repetition.json");
    private static string SystemSuspendPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".system-suspend");
    private static string SystemDiscardPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".system-discard");
    private static string LifecycleAckPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".lifecycle-ack");
    internal static string MatchPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + "-" + Guid.NewGuid().ToString("N") + ".match.json");

    internal static void Save(LeagueReservation reservation)
    {
        Validate(reservation, reservation.Id);
        Directory.CreateDirectory(DirectoryPath);
        LocalLeague.Write(ReservationPath(reservation.Id), reservation);
    }

    internal static LeagueReservation Read(Guid id)
    {
        var reservation = LocalLeague.Read<LeagueReservation>(ReservationPath(id));
        Validate(reservation, id);
        return reservation;
    }

    internal static LeagueEventStatus? Status(Guid id) =>
        File.Exists(StatusPath(id)) ? ReadStatus(id) : null;

    private static LeagueEventStatus ReadStatus(Guid id)
    {
        using var stream = new FileStream(StatusPath(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        return JsonSerializer.Deserialize<LeagueEventStatus>(stream, LocalApplicationRequest.Json)
            ?? throw new InvalidDataException("空のリーグ状態です。");
    }

    internal static void Update(Guid id, LeagueEventStatus status) => LocalLeague.Write(StatusPath(id), status);
    internal static bool Exists(Guid id) => File.Exists(ReservationPath(id));
    internal static bool IsExcluded(Guid id) => File.Exists(ExclusionPath(id));
    internal static bool IsRequested(Guid id) => Exists(id) && !IsExcluded(id) && !File.Exists(StopPath(id)) && !IsSystemSuspended(id);
    internal static bool IsSystemSuspended(Guid id) => File.Exists(SystemSuspendPath(id));
    internal static bool IsSystemDiscardRequested(Guid id) => File.Exists(SystemDiscardPath(id));

    internal static void SystemSuspend(Guid id, bool discard)
    {
        if (!Exists(id)) return;
        if (!IsSystemSuspended(id)) File.Delete(LifecycleAckPath(id));
        using (var marker = new FileStream(SystemSuspendPath(id), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { }
        if (discard)
            using (var marker = new FileStream(SystemDiscardPath(id), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { }
    }

    internal static void SystemResume(Guid id)
    {
        File.Delete(LifecycleAckPath(id));
        File.Delete(SystemDiscardPath(id));
        File.Delete(SystemSuspendPath(id));
    }

    internal static bool IsLifecycleAcknowledged(Guid id, string value)
    {
        try { return LocalLeague.Read<string>(LifecycleAckPath(id)) == value; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    internal static void AcknowledgeLifecycle(Guid id, string value) =>
        LocalLeague.Write(LifecycleAckPath(id), value);

    internal static void Exclude(Guid id)
    {
        if (!Exists(id)) return;
        // Keep the reservation available to a running fixture so it can finish and save its record.
        using var marker = new FileStream(ExclusionPath(id), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
    }

    internal static void Pause(Guid id)
    {
        // Reuse the original STOP marker so saved reservations can be resumed.
        using var marker = new FileStream(StopPath(id), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
    }

    internal static LeagueResume? ReadResume(Guid id)
    {
        try
        {
            using var stream = new FileStream(ResumePath(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return JsonSerializer.Deserialize<LeagueResume>(stream, LocalApplicationRequest.Json);
        }
        catch (FileNotFoundException) { return null; }
    }

    internal static LeagueRepetition? ReadRepetition(Guid id)
    {
        try
        {
            using var stream = new FileStream(RepetitionPath(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return JsonSerializer.Deserialize<LeagueRepetition>(stream, LocalApplicationRequest.Json)
                is { DelayMinutes: >= 0 and <= 1440 } repetition ? repetition : null;
        }
        catch (FileNotFoundException) { return null; }
    }

    internal static void SetRepetition(Guid id, int? delayMinutes)
    {
        if (delayMinutes is < 0 or > 1440) throw new ArgumentOutOfRangeException(nameof(delayMinutes));
        if (!Exists(id) || IsExcluded(id) || !Read(id).RotatingHour) return;
        if (delayMinutes is { } delay)
            LocalLeague.Write(RepetitionPath(id), new LeagueRepetition(DateTimeOffset.UtcNow, delay));
        else
            File.Delete(RepetitionPath(id));
    }

    internal static void Resume(Guid id, int? firstDelayMinutes = null, int? intervalMinutes = null)
    {
        if ((firstDelayMinutes is null) != (intervalMinutes is null) ||
            firstDelayMinutes is < 0 or > 1440 || intervalMinutes is < 1 or > 1440)
            throw new ArgumentOutOfRangeException(nameof(intervalMinutes));
        if (!Exists(id) || IsExcluded(id) || (!File.Exists(StopPath(id)) && !IsSystemSuspended(id))) return;
        var phase = Status(id)?.Phase;
        if (phase == LeagueEventPhase.Error || phase == LeagueEventPhase.Finished && ReadRepetition(id) is null) return;
        var command = new LeagueResume(Guid.NewGuid(), DateTimeOffset.UtcNow, firstDelayMinutes, intervalMinutes);
        LocalLeague.Write(ResumePath(id), command);
        File.Delete(StopPath(id));
        SystemResume(id);
    }

    internal static bool IsCurrent(Guid id, Guid? resumeId) => IsRequested(id) && ReadResume(id)?.Id == resumeId;

    internal static LeagueEventRow[] Listed()
    {
        if (!Directory.Exists(DirectoryPath)) return [];
        var rows = new List<LeagueEventRow>();
        foreach (var file in Directory.EnumerateFiles(DirectoryPath, "*.reservation.json"))
        {
            var name = Path.GetFileName(file);
            if (!Guid.TryParseExact(name[..^".reservation.json".Length], "N", out var id) || IsExcluded(id)) continue;
            try { rows.Add(new(Read(id), Status(id), File.Exists(StopPath(id)), ReadResume(id), ReadRepetition(id), IsSystemSuspended(id))); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { }
        }
        return rows.OrderBy(row => row.Reservation.CreatedAt).ToArray();
    }

    private static void Validate(LeagueReservation reservation, Guid id)
    {
        if (id == Guid.Empty || reservation.Id != id ||
            reservation.SchemaVersion != (reservation.RotatingHour ? LeagueReservation.RotatingVersion : LeagueReservation.Version) ||
            !LocalLeagueGameDefinition.IsValidGameKey(reservation.GameKey) ||
            string.IsNullOrWhiteSpace(reservation.Game) || !Path.IsPathFullyQualified(reservation.Executable) ||
            reservation.Players is not { Length: >= 2 } ||
            reservation.Players.Any(player => player is null || string.IsNullOrWhiteSpace(player.EntryId) || player.Options is null) ||
            reservation.Players.Select(player => player.EntryId).Distinct(StringComparer.Ordinal).Count() != reservation.Players.Length ||
            reservation.Interval <= TimeSpan.Zero || reservation.Interval > TimeSpan.FromHours(24) ||
            reservation.Jitter < TimeSpan.Zero || reservation.Jitter >= reservation.Interval / 2 ||
            reservation.HourlyStartMinute is < 0 or > 59 ||
            reservation.HourlyWindowMinutes is < 1 or > 60 ||
            reservation.HourlyWindowMinutes is not null && !reservation.RotatingHour ||
            reservation.RotatingHour && (reservation.Interval != TimeSpan.FromHours(1) || reservation.Jitter != TimeSpan.Zero ||
                LeagueHourRotation.ResolveStartMinute(reservation.GameKey, reservation.HourlyStartMinute) is null))
            throw new InvalidDataException("ローカルリーグの予約ファイルが不正です。");
    }
}
