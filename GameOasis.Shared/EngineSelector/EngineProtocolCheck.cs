namespace GameOasis.Shared.EngineSelector;

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

public sealed record EngineLaunchConfiguration(string Executable, string? Directory, string Arguments)
{
    public string? ResolveExecutable()
    {
        if (string.IsNullOrWhiteSpace(Executable)) return null;
        if (Find(Executable) is { } direct) return direct;
        if (Path.GetFileName(Executable) != Executable) return null;
        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            if (Find(Path.Combine(directory.Trim('"'), Executable)) is { } candidate) return candidate;
        return null;

        static string? Find(string path)
        {
            if (File.Exists(path)) return Path.GetFullPath(path);
            if (OperatingSystem.IsWindows() && !Path.HasExtension(path) && File.Exists(path + ".exe"))
                return Path.GetFullPath(path + ".exe");
            return null;
        }
    }

    public string GetWorkingDirectory(string executablePath) =>
        string.IsNullOrWhiteSpace(Directory) ? Path.GetDirectoryName(executablePath)! : Path.GetFullPath(Directory);

    // A cache key can be calculated without launching the engine or reading the executable contents.
    public string? GetFingerprint()
    {
        if (Executable == "random") return "random";
        if (string.IsNullOrWhiteSpace(Executable)) return null;
        try
        {
            if (ResolveExecutable() is not { } executable) return null;
            var file = new FileInfo(executable);
            var directory = GetWorkingDirectory(file.FullName);
            var launch = JsonSerializer.SerializeToUtf8Bytes(new
            {
                Path = file.FullName, Directory = directory, Arguments, file.Length, file.LastWriteTimeUtc, file.CreationTimeUtc
            });
            return Convert.ToHexString(SHA256.HashData(launch));
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

public sealed record EngineProtocolCheckResult(bool Confirmed, string Message);

/// <summary>The caller supplies the protocol's request and the response that proves support.</summary>
public static class EngineProtocolCheck
{
    public static Task<EngineProtocolCheckResult> RunAsync(EngineLaunchConfiguration launch,
        string command, Func<string, bool> confirms, CancellationToken cancellation = default) =>
        RunAsync(launch, command, confirms, TimeSpan.FromSeconds(10), cancellation);

    public static Task<EngineProtocolCheckResult> RunAsync(EngineLaunchConfiguration launch,
        string command, Func<string, bool> confirms, TimeSpan timeout, CancellationToken cancellation) =>
        RunAsync(launch, command, confirms, timeout, cancellation, "quit");

    public static async Task<EngineProtocolCheckResult> RunAsync(EngineLaunchConfiguration launch,
        string command, Func<string, bool> confirms, TimeSpan timeout, CancellationToken cancellation, string quitCommand)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var token = deadline.Token;
        if (launch.ResolveExecutable() is not { } path) return new(false, "実行ファイルが見つかりません。");
        var start = new ProcessStartInfo
        {
            FileName = path,
            WorkingDirectory = launch.GetWorkingDirectory(path),
            Arguments = launch.Arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (Path.GetExtension(path).Equals(".dll", StringComparison.OrdinalIgnoreCase))
        {
            start.FileName = "dotnet";
            start.Arguments = $"\"{path}\" {launch.Arguments}";
        }
        try
        {
            token.ThrowIfCancellationRequested();
            using var process = EngineLaunchNotifications.Start(start, path) ?? throw new InvalidOperationException();
            // Windows can delay process creation before the engine can receive the request.
            deadline.CancelAfter(timeout);
            var stderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null, token);
            try
            {
                await process.StandardInput.WriteLineAsync(command.AsMemory(), token).WaitAsync(token).ConfigureAwait(false);
                await process.StandardInput.FlushAsync(token).WaitAsync(token).ConfigureAwait(false);
                while (await process.StandardOutput.ReadLineAsync(token).AsTask().WaitAsync(token).ConfigureAwait(false) is { } line)
                    if (confirms(line.Trim())) return new(true, "");
                return new(false, "確認応答の前にエンジンが終了しました。");
            }
            finally
            {
                using var grace = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
                try
                {
                    if (!process.HasExited && !token.IsCancellationRequested)
                    {
                        await process.StandardInput.WriteLineAsync(quitCommand.AsMemory(), grace.Token).ConfigureAwait(false);
                        await process.StandardInput.FlushAsync(grace.Token).ConfigureAwait(false);
                        await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
                    }
                }
                catch (Exception error) when (error is IOException or InvalidOperationException or OperationCanceledException) { }
                if (!process.HasExited)
                {
                    using var termination = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    try
                    {
                        process.Kill(entireProcessTree: true);
                        await process.WaitForExitAsync(termination.Token).ConfigureAwait(false);
                    }
                    catch (Exception error) when (error is InvalidOperationException or OperationCanceledException) { }
                }
                deadline.Cancel();
                try { await stderr.ConfigureAwait(false); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return new(false, "確認応答がタイムアウトしました。");
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            return new(false, "エンジンを起動できないか、通信が途中で終了しました。");
        }
    }
}
