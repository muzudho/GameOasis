namespace KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.PlayRoom.Launching;

internal sealed record LeagueServiceRegistration(LocalLeagueGameDefinition Game, string Executable,
    IReadOnlyList<string>? LegacyExecutableNames = null, bool ForwardLegacyCommand = false)
{
    internal string GameKey => Game.GameKey;
}

/// <summary>Builds the process launch catalog from installed and bundled play-room registrations.</summary>
internal static partial class PlayRoomHostRegistry
{
    static partial void AddBundledPlayRooms(List<PlayRoomProcessRegistration> registrations);
    static partial void AddBundledLeagueServices(List<LeagueServiceRegistration> registrations);

    internal static IPlayRoomProcessLauncher CreateLauncher() => new RegisteredPlayRoomProcessLauncher(ReadPlayRooms);

    private static IReadOnlyList<PlayRoomProcessRegistration> ReadPlayRooms()
    {
        var registrations = new List<PlayRoomProcessRegistration>();
        foreach (var (app, manifest) in ReadRegisteredApplications(out _))
            foreach (var host in manifest.PlayRoomHosts ?? [])
                registrations.Add(new(host.GameId, host.RoomTypeId,
                    new ProcessPlayRoomLauncher(_ => CreateExecutableStartInfo(
                        manifest.PlayRoomExecutablePath(app.ManifestPath, host), usePackageDirectory: true))));
        AddBundledPlayRooms(registrations);
        return registrations;
    }

    internal static IReadOnlyList<LeagueServiceRegistration> ReadLeagueServices(out string? problem)
    {
        var services = new Dictionary<string, LeagueServiceRegistration>(StringComparer.Ordinal);
        foreach (var (app, manifest) in ReadRegisteredApplications(out problem))
        {
            try
            {
                if ((manifest.LocalLeague ?? LegacyLocalLeagueGames.Find(manifest.LocalLeagueGame)) is { } game)
                    services.TryAdd(game.GameKey, new(game, manifest.ExecutablePath(app.ManifestPath)));
            }
            catch (Exception error) when (IsRegistrationError(error))
            {
                Trace.TraceWarning("League service unavailable: {0}: {1}", app.Id, error.Message);
            }
        }
        foreach (var bundled in ReadBundledLeagueServices())
            if (File.Exists(bundled.Executable)) services.TryAdd(bundled.GameKey, bundled);
        return services.Values.ToArray();
    }

    private static List<(LocalApplicationRegistration App, LocalApplicationManifest Manifest)> ReadRegisteredApplications(out string? problem)
    {
        problem = null;
        var applications = new List<(LocalApplicationRegistration, LocalApplicationManifest)>();
        try
        {
            var catalog = new LocalApplicationCatalog(Path.Combine(LobbyDataDirectory.Root, "local-applications.local.json"));
            foreach (var app in catalog.Load())
            {
                try
                {
                    var manifest = LocalApplicationManifest.Read(app.ManifestPath);
                    if (manifest.Id == app.Id) applications.Add((app, manifest));
                }
                catch (Exception error) when (IsRegistrationError(error))
                {
                    Trace.TraceWarning("Play Room registration unavailable: {0}: {1}", app.Id, error.Message);
                }
            }
        }
        catch (Exception error) when (IsRegistrationError(error))
        {
            problem = error.Message;
            Trace.TraceWarning("Play Room catalog unavailable: {0}", error.Message);
        }
        return applications;
    }

    internal static IReadOnlyList<LeagueServiceRegistration> ReadBundledLeagueServices()
    {
        var registrations = new List<LeagueServiceRegistration>();
        AddBundledLeagueServices(registrations);
        return registrations;
    }

    internal static string ResolveLeagueExecutable(string gameKey, string executable)
    {
        var name = Path.GetFileNameWithoutExtension(executable);
        var bundled = ReadBundledLeagueServices().FirstOrDefault(item => item.GameKey == gameKey &&
            (item.LegacyExecutableNames?.Contains(name, StringComparer.OrdinalIgnoreCase) == true ||
             string.Equals(Path.GetFileNameWithoutExtension(item.Executable), name, StringComparison.OrdinalIgnoreCase)));
        if (bundled is null) return executable;
        return ReadLeagueServices(out _).FirstOrDefault(item => item.GameKey == gameKey)?.Executable ?? bundled.Executable;
    }

    internal static ProcessStartInfo CreateExecutableStartInfo(string executable, bool usePackageDirectory = false)
    {
        var isAssembly = Path.GetExtension(executable).Equals(".dll", StringComparison.OrdinalIgnoreCase);
        var start = new ProcessStartInfo(isAssembly ? "dotnet" : executable) { UseShellExecute = false };
        if (isAssembly) start.ArgumentList.Add(executable);
        if (usePackageDirectory) start.WorkingDirectory = Path.GetDirectoryName(executable);
        return start;
    }

    internal static ProcessStartInfo CreateLeagueMatchStartInfo(string executable, string requestPath)
    {
        var start = CreateExecutableStartInfo(executable, usePackageDirectory: true);
        start.CreateNoWindow = true;
        start.ArgumentList.Add(LeagueGameRequest.Command);
        start.ArgumentList.Add(Path.GetFullPath(requestPath));
        return start;
    }

    internal static int ForwardLegacyLeagueMatch(string requestPath)
    {
        var bundled = ReadBundledLeagueServices().FirstOrDefault(item => item.ForwardLegacyCommand);
        var service = bundled is null ? null : ReadLeagueServices(out _)
            .FirstOrDefault(item => item.GameKey == bundled.GameKey) ?? bundled;
        try
        {
            if (service is null) throw new InvalidOperationException("No legacy league service is registered.");
            using var process = Process.Start(CreateLeagueMatchStartInfo(service.Executable, requestPath))
                ?? throw new IOException("対局サービスを起動できませんでした。");
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            LocalLeague.Write(LocalLeague.ResultPath(requestPath), new LeagueGameResult(null, null,
                service is null ? error.Message : $"{service.Executable}: {error.Message}"));
            return 1;
        }
    }

    private static bool IsRegistrationError(Exception error) =>
        error is IOException or UnauthorizedAccessException or ArgumentException or FormatException or JsonException;
}
