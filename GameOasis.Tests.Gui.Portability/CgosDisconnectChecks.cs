namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.Gui.Connectors;
using KifuwarabeGo2026.GameOasis.Application.Connections;
using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.Connect;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using OasisGo.Connectors.Cgos.Gui;
using OasisGo.Connectors.Cgos.Protocol.Observability;

internal static class CgosDisconnectChecks
{
    internal const string FixtureHost = "cgos-disconnect-fixture";
    private const string Player = "cgos-primary";
    private const string Admin = "cgos-admin";
    private const string Ready = "# Test CGOS host is ready.";

    internal static async Task RunAsync(string? manifest = null)
    {
        manifest ??= ConnectorModuleChecks.FindDevelopmentManifest();
        var directory = Directory.CreateTempSubdirectory("game-oasis-cgos-disconnect-");
        try
        {
            var fileName = typeof(CgosDisconnectChecks).Assembly.GetName().Name + (OperatingSystem.IsWindows() ? ".exe" : "");
            var executable = Path.Combine(AppContext.BaseDirectory, fileName);
            var services = new CgosConnectionServices(() => directory.FullName, name => name,
                _ => { }, _ => { }, (_, _) => false, (_, _) => { });
            using var handle = ConnectorGuiModuleLoader.LoadOwned(manifest, CgosGuiHost.SharedAssemblies)
                ?? throw new InvalidOperationException("The CGOS GUI module was not found.");
            using var registry = new RemoteConnectionRegistry();
            var presentation = (ICgosGuiPresentation)handle.Module;
            var background = (IConnectorBackgroundUpdate)handle.Module;
            var port = 4081;
            var ready = false;
            var gui = new CgosGuiHost(() => { }, _ => { },
                new CgosRuntimeHost(services, () => new("Fixture", FixtureHost, port, "", ""),
                    _ => new(null, "", "", true), _ => "", _ => "Fixture", () => true, () => { },
                    (_, status) => ready |= status.Output.Contains(Ready),
                    _ => { }, _ => { }, _ => { }, _ => { }, () => new(false, false, false, false, false),
                    _ => { }, () => { }, () => { }, (_, _) => { }), (_, _) => { });
            handle.Module.Initialize(new ConnectorGuiContext
            {
                GetService = type => type == typeof(CgosGuiHost) ? gui : null,
                Drawing = () => throw new InvalidOperationException("Headless test."),
                DrawBackground = () => { }, Clipboard = null!, OpenFile = (_, _) => null,
                Engines = () => [], Entries = () => [], Identities = () => [],
                FindConnector = _ => new("", "Fixture", "CGOS", "", "", executable, manifest),
                OpenServerSelector = (_, _, _, _) => { }, ReturnToLobby = () => { },
                ShowMessage = (_, _) => { }, Log = (_, _) => { },
                RegisterConnection = (id, activity, stop, dispose) => registry.Register(id, () =>
                {
                    var current = activity();
                    return new(current.IsRunning, Enum.Parse<RemoteConnectionPhase>(current.Phase), current.Status);
                }, stop, dispose),
                CanStart = registry.CanStart,
                Started = (id, info) => registry.Started(id, new(info.Connector, info.Game, info.Destination, info.Entry)),
            });

            RemoteConnectionSnapshot Row(string id)
            {
                background.UpdateConnections();
                return registry.Snapshots().Single(row => row.Id == id);
            }
            Task<bool> Stop(string id) => registry.StopAsync(id, Row(id).RunId);
            bool IsReady(string id) { _ = Row(id); return ready; }

            presentation.Runtime.Toggle(GoStone.Black);
            await WaitUntilAsync(() => IsReady(Player));
            presentation.Runtime.Game.ProcessLogLine(CgosNotificationJsonLines.Format(new CgosGameOverNotification("black", "B+R")));
            Check(presentation.Runtime.Game.IsFinished, "the fixture must have a previous result to guard against a stale finished label");
            Check(await Stop(Player), "the requested stop should succeed");
            Check(Row(Player).Activity is { Phase: RemoteConnectionPhase.Disconnected, IsRunning: false, Status: "STOPPED" },
                "a host returning cancellation on quit must remain disconnected after a refresh");

            port = 4082;
            presentation.Runtime.Toggle(GoStone.Black);
            await WaitUntilAsync(() => !Row(Player).Activity.IsRunning);
            Check(Row(Player).Activity.Phase == RemoteConnectionPhase.Error,
                "an unexpected host exit after restarting must still report an error");
            _ = await Stop(Player);
            Check(Row(Player).Activity.Phase == RemoteConnectionPhase.Error, "a late stop must preserve an existing error");

            port = 4083;
            ready = false;
            presentation.Runtime.Toggle(null);
            await WaitUntilAsync(() => IsReady(Admin));
            var stopping = Stop(Admin);
            Check(Row(Admin).Activity.Phase == RemoteConnectionPhase.Stopping, "a host that ignores quit must show stopping");
            Check(await stopping, "a successful forced shutdown should complete the requested disconnect");
            Check(Row(Admin).Activity is { Phase: RemoteConnectionPhase.Disconnected, IsRunning: false },
                "the forced shutdown must wait for the host to exit before reporting it stopped");
            Console.WriteLine("PASS: CGOS module connection list reports manual cancellation, unexpected exit, and forced disconnect.");
        }
        finally { directory.Delete(recursive: true); }
    }

    internal static int RunFixture(string port)
    {
        if (port == "4082") return 23;
        Console.WriteLine(Ready);
        Console.Out.Flush();
        if (port == "4083") Thread.Sleep(Timeout.Infinite);
        return Console.ReadLine() == "quit" ? 130 : 24;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!condition()) await Task.Delay(25, timeout.Token);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
