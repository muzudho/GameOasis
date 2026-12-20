namespace GameOasis.Shared.LocalApplications;

using System.Diagnostics;
using System.Text.Json;

public sealed record LeaguePlayer(string EntryId, string Name, string Executable, string Arguments,
    string? WorkingDirectory, IReadOnlyDictionary<string, string> Options)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? OptionsPreset { get; init; }
}

public sealed record LeagueFixture(LeaguePlayer First, LeaguePlayer Second);

public sealed record LeagueGameRequest(int SchemaVersion, int ParentProcessId, LeaguePlayer First,
    LeaguePlayer Second, string RecordDirectory)
{
    public string? ProgressPath { get; init; }
    public const string Command = "--game-oasis-league-match";
    public const int Version = 1;
}

/// <summary>Optional live match information published by a league playroom.</summary>
public sealed record LeagueGameProgress(double? FirstRemainingSeconds, double? SecondRemainingSeconds, int MoveNumber);

public enum LeagueOutcome { FirstWin, SecondWin, Draw }

public sealed record LeagueGameResult(LeagueOutcome? Outcome, string? RecordPath, string? Error, bool FileOperationFailed = false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool DiscardedByRequest { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsDiscarded => FileOperationFailed || DiscardedByRequest;
}

public static class LocalLeague
{
    private const int PublishRetryCount = 10;
    private const int PublishRetryDelayMilliseconds = 100;

    public static string ProgressPath(string requestPath) => requestPath + ".progress.json";

    public static void ReportProgress(LeagueGameRequest request, LeagueGameProgress progress)
    {
        if (string.IsNullOrWhiteSpace(request.ProgressPath)) return;
        try { Write(request.ProgressPath, progress); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    public static IEnumerable<LeagueFixture> RoundRobin(IReadOnlyList<LeaguePlayer> players, bool reverse)
    {
        for (var i = 0; i < players.Count - 1; i++)
            for (var j = i + 1; j < players.Count; j++)
            {
                var first = (i + j) % 2 == 1 ? players[i] : players[j];
                var second = first == players[i] ? players[j] : players[i];
                yield return new(first, second);
                if (reverse) yield return new(second, first);
            }
    }

    public static void Write<T>(string path, T value)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value, LocalApplicationRequest.Json));
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    File.Move(temporary, path, overwrite: true);
                    return;
                }
                catch (Exception error) when (OperatingSystem.IsWindows() && attempt < PublishRetryCount &&
                    (error is IOException && (error.HResult & 0xffff) is 32 or 33 ||
                     error is UnauthorizedAccessException && File.Exists(path)))
                {
                    // Windows can reject replacing an existing file until a reader closes its handle.
                    Thread.Sleep(PublishRetryDelayMilliseconds);
                }
            }
        }
        finally { File.Delete(temporary); }
    }

    public static T Read<T>(string path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(path), LocalApplicationRequest.Json)
        ?? throw new InvalidDataException("空のリーグデータです。");

    public static string ResultPath(string requestPath) => requestPath + ".result";
    public static string StopPath(string requestPath) => requestPath + ".stop";

    public static async Task<int> RunMatch(string path, Func<LeagueGameRequest, CancellationToken, Task<LeagueGameResult>> play)
    {
        // Let remote match processes take precedence under CPU contention.
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var process = Process.GetCurrentProcess();
                process.PriorityClass = ProcessPriorityClass.BelowNormal;
            }
            catch (System.ComponentModel.Win32Exception) { }
            catch (InvalidOperationException) { }
        }

        LeagueGameResult result;
        try
        {
            var request = Read<LeagueGameRequest>(path);
            if (request.SchemaVersion != LeagueGameRequest.Version || request.ParentProcessId <= 0 ||
                request.First is null || request.Second is null || request.First.EntryId == request.Second.EntryId ||
                !Path.IsPathFullyQualified(request.RecordDirectory))
                throw new InvalidDataException("ローカルリーグの対局要求が不正です。");

            using var stop = new CancellationTokenSource();
            var monitor = WatchParentAsync(request.ParentProcessId, StopPath(path), stop);
            try
            {
                stop.Token.ThrowIfCancellationRequested();
                result = await play(request, stop.Token).ConfigureAwait(false);
            }
            finally
            {
                await stop.CancelAsync().ConfigureAwait(false);
                await monitor.ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { result = new(null, null, "対局を中断しました。"); }
        catch (Exception error) when (error is not OutOfMemoryException) { result = new(null, null, error.Message); }

        Write(ResultPath(path), result);
        return result.Outcome.HasValue ? 0 : 1;
    }

    private static async Task WatchParentAsync(int processId, string stopPath, CancellationTokenSource stop)
    {
        try
        {
            using var parent = Process.GetProcessById(processId);
            while (!parent.HasExited && !File.Exists(stopPath))
                await Task.Delay(100, stop.Token).ConfigureAwait(false);
            await stop.CancelAsync().ConfigureAwait(false);
        }
        catch (ArgumentException) { await stop.CancelAsync().ConfigureAwait(false); }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }
}
