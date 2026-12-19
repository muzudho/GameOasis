namespace GameOasis.Shared.LocalApplications;

using System.ComponentModel;
using System.Diagnostics;
using GameOasis.Shared.EngineSelector;

/// <summary>A private one-shot request to a play room's engine protocol checker.</summary>
public sealed record EngineProtocolServiceRequest(int SchemaVersion, string Protocol, EngineLaunchConfiguration Launch, TimeSpan? MaximumWait)
{
    public const int Version = 1;
    public const string Command = "--game-oasis-check-engine-protocol";
}

public static class LocalApplicationEngineProtocolService
{
    public static bool IsValidProtocolId(string? protocol) => protocol is { Length: > 0 and <= 80 } &&
        char.IsAsciiLetterOrDigit(protocol[0]) && protocol.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');

    public static async Task<int> RunAsync(string requestPath, string protocol,
        Func<EngineLaunchConfiguration, TimeSpan?, CancellationToken, Task<EngineProtocolCheckResult>> check)
    {
        var request = LocalLeague.Read<EngineProtocolServiceRequest>(requestPath);
        if (request.SchemaVersion != EngineProtocolServiceRequest.Version || request.Protocol != protocol ||
            request.Launch is null || request.MaximumWait is { } wait && wait <= TimeSpan.Zero)
            throw new InvalidDataException("Invalid engine protocol check request.");
        var result = await check(request.Launch, request.MaximumWait, CancellationToken.None).ConfigureAwait(false);
        LocalLeague.Write(LocalLeague.ResultPath(requestPath), result);
        return 0;
    }

    public static async Task<EngineProtocolCheckResult> CheckAsync(string executable, string protocol,
        EngineLaunchConfiguration launch, TimeSpan? maximumWait, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var temporary = Directory.CreateTempSubdirectory("oasis-protocol-");
        var path = Path.Combine(temporary.FullName, "request.json");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        try
        {
            LocalLeague.Write(path, new EngineProtocolServiceRequest(EngineProtocolServiceRequest.Version, protocol, launch, maximumWait));
            var assembly = Path.GetExtension(executable).Equals(".dll", StringComparison.OrdinalIgnoreCase);
            var start = new ProcessStartInfo(assembly ? "dotnet" : executable)
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(executable)!,
            };
            if (assembly) start.ArgumentList.Add(executable);
            start.ArgumentList.Add(EngineProtocolServiceRequest.Command);
            start.ArgumentList.Add(path);
            using var process = Process.Start(start) ?? throw new IOException("Protocol checker could not start.");
            deadline.CancelAfter(TimeSpan.FromSeconds(75) + (maximumWait ?? TimeSpan.FromMinutes(5)));
            try
            {
                await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
                if (process.ExitCode != 0 || !File.Exists(LocalLeague.ResultPath(path)))
                    return new(false, "プレイルームのプロトコル確認結果を取得できませんでした。");
                return LocalLeague.Read<EngineProtocolCheckResult>(LocalLeague.ResultPath(path));
            }
            finally
            {
                if (!process.HasExited)
                {
                    try { process.Kill(entireProcessTree: true); }
                    catch (InvalidOperationException) { }
                    using var termination = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    try { await process.WaitForExitAsync(termination.Token).ConfigureAwait(false); }
                    catch (OperationCanceledException) { }
                }
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return new(false, "プレイルームのプロトコル確認がタイムアウトしました。");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or System.Text.Json.JsonException)
        {
            return new(false, error.Message);
        }
        finally
        {
            try { temporary.Delete(recursive: true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
