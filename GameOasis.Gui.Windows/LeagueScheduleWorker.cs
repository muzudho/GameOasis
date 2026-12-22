namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;

internal static class LeagueScheduleWorker
{
    internal const string Command = "--event-schedule-worker";

    internal static void EnsureStarted()
    {
        if (!LeagueEventStore.Listed().Any(row => row.IsActive && !LeagueEventStore.IsSystemSuspended(row.Reservation.Id))) return;
        using (var probe = TryAcquireLease())
        {
            if (probe is null) return;
        }
        var executable = Environment.ProcessPath ?? throw new IOException("イベントスケジュールを起動できませんでした。");
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Assembly.GetEntryAssembly()!.Location);
        start.ArgumentList.Add(Command);

        using var worker = Process.Start(start) ?? throw new IOException("イベントスケジュールを起動できませんでした。");
    }

    private static FileStream? TryAcquireLease()
    {
        Directory.CreateDirectory(LeagueEventStore.DirectoryPath);
        try { return new FileStream(LeagueEventStore.LeasePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33) { return null; }
    }

    internal static bool IsRunning()
    {
        using var lease = TryAcquireLease();
        return lease is null;
    }

    internal static async Task RunAsync(CancellationToken token = default)
    {
        using var lease = TryAcquireLease();
        if (lease is null) return;
        using var rotation = new SemaphoreSlim(1);
        var running = new Dictionary<Guid, (CancellationTokenSource Cancellation, Task Task)>();
        try
        {
            while (!token.IsCancellationRequested)
            {
                foreach (var (id, run) in running.ToArray())
                {
                    if (run.Task.IsCompleted)
                    {
                        running.Remove(id);
                        run.Cancellation.Dispose();
                        await run.Task;
                    }
                    else if (!LeagueEventStore.Exists(id) || LeagueEventStore.IsSystemDiscardRequested(id))
                        run.Cancellation.Cancel();
                }

                var rows = LeagueEventStore.Listed();
                foreach (var row in rows)
                {
                    var id = row.Reservation.Id;
                    if (running.ContainsKey(id)) continue;
                    if (LeagueEventStore.IsSystemSuspended(id))
                    {
                        if (!LeagueEventStore.IsLifecycleAcknowledged(id, "suspended"))
                            LeagueEventStore.AcknowledgeLifecycle(id, "suspended");
                        continue;
                    }
                    if (!row.IsActive) continue;
                    var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                    running.Add(id, (cancellation, RunLeagueAsync(row, rotation, cancellation.Token)));
                    LeagueEventStore.AcknowledgeLifecycle(id, "running");
                }
                if (running.Count == 0 && rows.Any(row => LeagueEventStore.IsSystemSuspended(row.Reservation.Id)) &&
                    !rows.Any(row => row.IsActive && !LeagueEventStore.IsSystemSuspended(row.Reservation.Id))) return;
                await Task.Delay(500, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            foreach (var run in running.Values) run.Cancellation.Cancel();
            try { await Task.WhenAll(running.Values.Select(run => run.Task)); }
            finally
            {
                foreach (var run in running.Values) run.Cancellation.Dispose();
            }
        }
    }

    private static async Task RunLeagueAsync(LeagueEventRow row, SemaphoreSlim rotation, CancellationToken token)
    {
        var id = row.Reservation.Id;
        try { await LocalLeagueRun.RunAsync(id, token, rotation: rotation); }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            if (LeagueEventStore.IsSystemDiscardRequested(id) && LeagueEventStore.Status(id) is { Phase: LeagueEventPhase.Playing } state)
                LeagueEventStore.Update(id, state with { Phase = LeagueEventPhase.Queued, NextAt = null, LastFileIssue = "終了操作で対局を破棄しました。" });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or Win32Exception or ArgumentException)
        {
            if (!LeagueEventStore.Exists(id)) return;
            ApplicationErrorLog.Write("EVENT SCHEDULE", "The scheduled league failed.", error);
            var state = LeagueEventStore.Status(id) ?? row.Status ??
                new LeagueEventStatus(row.Reservation.CreatedAt, null, LeagueEventPhase.Queued, 0, 0, null, []);
            LeagueEventStore.Update(id, state with { Phase = LeagueEventPhase.Error, Error = error.Message, NextAt = null });
        }
    }
}
