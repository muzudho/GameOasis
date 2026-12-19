namespace KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Contracts.Common;
using KifuwarabeGo2026.GameOasis.Contracts.PlayRoom;

/// <summary>同じGUI配布ディレクトリーにある囲碁Play Room Hostを解決します。</summary>
internal static class GoPlayRoomHostProcessStartInfoFactory
{
    private const string HostName = "KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows";

    public static ProcessStartInfo CreateStdio(PlayRoomLaunchRequest request)
    {
        var start = Create(request);
        start.ArgumentList.Add("--stdio");
        return start;
    }

    public static ProcessStartInfo Create(PlayRoomLaunchRequest request)
    {
        if (request.RoomTypeId != PlayRoomIds.Match || request.GameId != GameOasisOfficialNames.Go)
            throw new InvalidOperationException($"No process Play Room Host is registered for {request.RoomTypeId}/{request.GameId}.");

        return CreateStartInfo(ResolveExecutable());
    }

    public static string ResolveExecutable()
    {
        var executablePath = Path.Combine(AppContext.BaseDirectory, HostName + ".exe");
        if (File.Exists(executablePath)) return executablePath;

        var assemblyPath = Path.Combine(AppContext.BaseDirectory, HostName + ".dll");
        if (File.Exists(assemblyPath)) return assemblyPath;

        var configurationDirectory = Directory.GetParent(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var repositoryDirectory = configurationDirectory?.Parent?.Parent?.Parent;
        if (configurationDirectory is not null && repositoryDirectory is not null)
        {
            var developmentAssemblyPath = Path.Combine(
                repositoryDirectory.FullName,
                "OasisGo",
                HostName,
                "bin",
                configurationDirectory.Name,
                "net8.0",
                HostName + ".dll");
            if (File.Exists(developmentAssemblyPath)) return developmentAssemblyPath;
        }

        return executablePath;
    }

    /// <summary>旧版でGame Oasis自身を指定した囲碁リーグ予約を現在の対局サービスへ接続します。</summary>
    public static string ResolveLeagueExecutable(string gameKey, string executable)
    {
        var name = Path.GetFileNameWithoutExtension(executable).ToLowerInvariant();
        return gameKey == "Go" && (name is "gameoasis" or "kifuwarabego2026.gui" or
            "kifuwarabego2026.gameoasis.gui" or "kifuwarabego2026.gameoasis.gui.windows")
            ? ResolveExecutable() : executable;
    }

    public static ProcessStartInfo CreateLeagueMatch(string requestPath)
    {
        var executable = ResolveExecutable();
        var start = CreateStartInfo(executable);
        start.WorkingDirectory = Path.GetDirectoryName(executable);
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.ArgumentList.Add(LeagueGameRequest.Command);
        start.ArgumentList.Add(Path.GetFullPath(requestPath));
        return start;
    }

    public static int ForwardLeagueMatch(string requestPath)
    {
        try
        {
            using var process = Process.Start(CreateLeagueMatch(requestPath))
                ?? throw new IOException("囲碁の対局サービスを起動できませんでした。");
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            LocalLeague.Write(LocalLeague.ResultPath(requestPath),
                new LeagueGameResult(null, null, $"{ResolveExecutable()}: {error.Message}"));
            return 1;
        }
    }

    private static ProcessStartInfo CreateStartInfo(string executable)
    {
        if (!Path.GetExtension(executable).Equals(".dll", StringComparison.OrdinalIgnoreCase))
            return new ProcessStartInfo(executable);

        var dotnet = new ProcessStartInfo("dotnet");
        dotnet.ArgumentList.Add(executable);
        return dotnet;
    }
}
