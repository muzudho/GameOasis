namespace GameOasis.Shared.EngineSelector;

using System.Diagnostics;
using System.Text.Json;

public enum EngineLaunchPhase { Starting, Started, Failed }

public sealed record EngineLaunchNotice(Guid Id, string Executable, EngineLaunchPhase Phase, DateTimeOffset At);

/// <summary>Optional reporting of engine launches to the owning Game Oasis process.</summary>
public static class EngineLaunchNotifications
{
    public const string DirectoryVariable = "GAME_OASIS_ENGINE_LAUNCH_NOTICES";

    public static Process? Start(ProcessStartInfo startInfo, string? enginePath = null)
    {
        var process = new Process { StartInfo = startInfo };
        try
        {
            if (Start(process, enginePath)) return process;
        }
        catch { process.Dispose(); throw; }
        process.Dispose();
        return null;
    }

    public static bool Start(Process process, string? enginePath = null)
    {
        using var attempt = Begin(enginePath ?? process.StartInfo.FileName);
        var started = process.Start();
        if (started) attempt.Started();
        return started;
    }

    public static LaunchAttempt Begin(string executable)
    {
        var attempt = new LaunchAttempt(executable);
        try { _ = global::GameOasis.Shared.EngineProfiles.EngineProfile.ReadForExecutable(executable); return attempt; }
        catch { attempt.Dispose(); throw; }
    }

    public sealed class LaunchAttempt : IDisposable
    {
        private readonly string? directory = Environment.GetEnvironmentVariable(DirectoryVariable);
        private readonly Guid id = Guid.NewGuid();
        private readonly string executable;
        private bool completed;

        internal LaunchAttempt(string executable)
        {
            this.executable = executable;
            Publish(EngineLaunchPhase.Starting);
        }

        public void Started()
        {
            if (completed) return;
            completed = true;
            Publish(EngineLaunchPhase.Started);
        }

        public void Dispose()
        {
            if (completed) return;
            completed = true;
            Publish(EngineLaunchPhase.Failed);
        }

        private void Publish(EngineLaunchPhase phase)
        {
            if (string.IsNullOrWhiteSpace(directory)) return;
            string? temporary = null;
            try
            {
                // The lobby owns the directory. A child must never recreate it after shutdown.
                var file = Path.Combine(directory, $"{id:N}-{(int)phase}.json");
                temporary = file + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(new EngineLaunchNotice(id, executable, phase, DateTimeOffset.Now)));
                File.Move(temporary, file);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
            finally
            {
                try { if (temporary is not null) File.Delete(temporary); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
            }
        }
    }
}

/// <summary>A directory unique to a lobby session, inherited by its child processes.</summary>
public sealed class EngineLaunchInbox : IDisposable
{
    private readonly string path;
    private readonly string? previousDirectory;

    public EngineLaunchInbox(string root)
    {
        path = Path.Combine(root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        previousDirectory = Environment.GetEnvironmentVariable(EngineLaunchNotifications.DirectoryVariable);
        Environment.SetEnvironmentVariable(EngineLaunchNotifications.DirectoryVariable, path);
    }

    public IReadOnlyList<EngineLaunchNotice> ReadPending()
    {
        var notices = new List<EngineLaunchNotice>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*.json"))
            {
                try
                {
                    if (JsonSerializer.Deserialize<EngineLaunchNotice>(File.ReadAllText(file)) is { } notice &&
                        notice.Id != Guid.Empty && !string.IsNullOrWhiteSpace(notice.Executable) && Enum.IsDefined(notice.Phase))
                        notices.Add(notice);
                    File.Delete(file);
                }
                catch (JsonException) { File.Delete(file); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return notices.OrderBy(notice => notice.At).ThenBy(notice => notice.Phase).ToArray();
    }

    public void Dispose()
    {
        if (Environment.GetEnvironmentVariable(EngineLaunchNotifications.DirectoryVariable) == path)
            Environment.SetEnvironmentVariable(EngineLaunchNotifications.DirectoryVariable, previousDirectory);
        try { Directory.Delete(path, recursive: true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
