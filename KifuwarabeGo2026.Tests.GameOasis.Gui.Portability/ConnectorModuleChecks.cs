namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Reflection;
using global::GameOasis.Shared.Gui.Connectors;
using Microsoft.Xna.Framework;
using KifuwarabeGo2026.GameOasis.Application.Connections;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.Connect;
using OasisGo.Connectors.Cgos.Gui;

internal static class ConnectorModuleChecks
{
    public static void Run(string? manifestPath = null)
    {
        var references = typeof(KifuwarabeGo2026.GameOasis.Gui.Game1).Assembly.GetReferencedAssemblies();
        if (references.Any(a => a.Name!.StartsWith("OasisShogi", StringComparison.Ordinal) || a.Name == "OasisGo.Connectors.Cgos.Gui.Module"))
            throw new InvalidOperationException("The host has a static reference to a connector implementation.");

        var manifest = manifestPath ?? FindDevelopmentManifest();
        AssertUnloaded(VerifyHostLoad(ConnectorRegistrationCatalog.BundledCgos with { ManifestPath = manifest }));
        if (manifestPath is null) AssertUnloaded(VerifyHostLoad(ConnectorRegistrationCatalog.BundledCgos));
        AssertUnloaded(VerifyModule(manifest));
        AssertUnloaded(VerifyModule(manifest));
        PortabilityChecks.VerifyCgosConnectorMigration();
        Console.WriteLine("PASS: dynamic CGOS GUI, existing control geometry, four routes, unload/reload and observation");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference VerifyHostLoad(ConnectorRegistration registration)
    {
        var readModule = typeof(KifuwarabeGo2026.GameOasis.Gui.Game1).GetMethod("ReadConnectorGuiModule",
            BindingFlags.Static | BindingFlags.NonPublic) ?? throw new InvalidOperationException("Missing host loader.");
        object?[] arguments = [registration, null];
        using var handle = readModule.Invoke(null, arguments) as LoadedConnectorGuiModule
            ?? throw new InvalidOperationException("The configured connector GUI could not be loaded.");
        if (handle.Module is not ICgosGuiPresentation || handle.Module.Id != registration.Id ||
            arguments[1] is not string resolved || !File.Exists(resolved))
            throw new InvalidOperationException("The host did not resolve the connector's manifest and shared contracts.");
        if (!string.IsNullOrEmpty(registration.ManifestPath) && resolved != registration.ManifestPath)
            throw new InvalidOperationException("The host must prefer the registered GUI manifest.");
        return new WeakReference(AssemblyLoadContext.GetLoadContext(handle.Module.GetType().Assembly)!);
    }

    private static void AssertUnloaded(WeakReference context)
    {
        for (var attempt = 0; attempt < 10 && context.IsAlive; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        if (context.IsAlive) throw new InvalidOperationException("The CGOS GUI remained in memory after release.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference VerifyModule(string manifest)
    {
        using var handle = ConnectorGuiModuleLoader.LoadOwned(manifest, CgosGuiHost.SharedAssemblies)
            ?? throw new InvalidOperationException("CGOS presentation was not declared in the manifest.");
        var module = handle.Module;
        var context = AssemblyLoadContext.GetLoadContext(module.GetType().Assembly);
        if (module is not ICgosGuiPresentation presentation || context?.IsCollectible != true)
            throw new InvalidOperationException("Expected CGOS presentation in a collectible context.");
        if (module is not global::GameOasis.Shared.LocalApplications.IApplicationLifecycleParticipant)
            throw new InvalidOperationException("CGOS must expose the shared application lifecycle contract.");
        if (module.GetType().Assembly.GetReferencedAssemblies().Any(a => a.Name == "KifuwarabeGo2026.GameOasis.Gui"))
            throw new InvalidOperationException("The module should not reference the host GUI.");

        var opened = false;
        ICgosGuiPresentation? drawn = null;
        CgosView? selection = null;
        using var registry = new RemoteConnectionRegistry();
        var slots = new List<string>();
        var unrelatedStopped = false;
        registry.Register("csa-fixture", () => new(true, RemoteConnectionPhase.Playing, "LIVE"),
            () => { unrelatedStopped = true; return System.Threading.Tasks.Task.CompletedTask; }, () => { });
        var csaRun = registry.Started("csa-fixture", new("CSA", "Shogi", "Fixture", "Entry"));
        var foreground = true;
        var statusSlots = new HashSet<KifuwarabeGo2026.Reference.PlayDomain.Go.GoStone?>();
        var host = new CgosGuiHost(() => opened = true, view => selection = view,
            new CgosRuntimeHost(
                new(() => "", name => name, _ => { }, _ => { }, (_, _) => false, (_, _) => { }),
                () => new("Fixture", "127.0.0.1", 4081, "", ""), _ => throw new InvalidOperationException("The fixture does not start a process."),
                _ => "", _ => null, () => false, () => { }, (player, _) => statusSlots.Add(player), _ => { }, _ => { }, _ => { }, _ => { },
                () => new(foreground, false, false, false, false), _ => { }, () => { }, () => { }, (_, _) => { }),
            (gui, _) => drawn = gui);
        module.Initialize(new ConnectorGuiContext
        {
            GetService = type => type == typeof(CgosGuiHost) ? host : null,
            Drawing = () => throw new InvalidOperationException("Headless check"), DrawBackground = () => { },
            Clipboard = null!, OpenFile = (_, _) => null, Engines = () => [], Entries = () => [], Identities = () => [],
            FindConnector = _ => null, OpenServerSelector = (_, _, _, _) => { }, ReturnToLobby = () => { },
            ShowMessage = (_, _) => { }, Log = (_, _) => { }, RegisterConnection = (id, activity, stop, dispose) =>
            {
                slots.Add(id);
                registry.Register(id, () =>
                {
                    var state = activity();
                    return new(state.IsRunning, Enum.Parse<RemoteConnectionPhase>(state.Phase), state.Status, state.MoveNumber, state.CanWatch);
                }, stop, dispose);
            },
            CanStart = _ => false, Started = (_, _) => { }
        });
        module.Open();
        if (!opened) throw new InvalidOperationException("The CGOS home entry was not routed to the loaded module.");
        module.Draw(Point.Zero);
        if (!ReferenceEquals(drawn, presentation)) throw new InvalidOperationException("The loaded module did not draw its own presentation.");
        if (!slots.SequenceEqual(new[] { "cgos-primary", "cgos-practice", "cgos-admin" }))
            throw new InvalidOperationException("CGOS did not register its own three connections.");
        if (module.OpenConnection("csa-fixture", true))
            throw new InvalidOperationException("CGOS accepted another connector's connection.");
        foreach (var target in new[] { ("cgos-primary", false), ("cgos-practice", false), ("cgos-admin", false), ("cgos-primary", true) })
            if (!module.OpenConnection(target.Item1, target.Item2) || selection != (target.Item2 ? CgosView.Watch : CgosView.Connection))
                throw new InvalidOperationException("A CGOS connection entry was not routed to the loaded module.");
        presentation.Runtime.LeaveWatch();
        if (selection != CgosView.Connection) throw new InvalidOperationException("Leaving watch must return to the CGOS connection.");
        ((IConnectorBackgroundUpdate)module).UpdateConnections();
        if (statusSlots.Count != 3) throw new InvalidOperationException("CGOS did not publish all three connection states.");
        foreground = false;
        module.Hide();
        if (slots.Any(id => !registry.CanStart(id)))
            throw new InvalidOperationException("Hiding the CGOS view removed its connection slots.");
        foreach (var id in slots) registry.Unregister(id);
        if (unrelatedStopped || !registry.IsBusy("csa-fixture") || registry.Snapshots().Single().RunId != csaRun)
            throw new InvalidOperationException("Unloading CGOS changed another connector's connection.");

        if (presentation.LoginPage.BlackConnectButton.Bounds != new Rectangle(304, 748, 396, 48) ||
            presentation.LoginPage.WhiteConnectButton.Bounds != new Rectangle(762, 748, 396, 48) ||
            presentation.LoginPage.AdminConnectButton.Bounds != new Rectangle(1220, 648, 396, 48) ||
            presentation.WatchPage.LeaveViewButton.Bounds != new Rectangle(1480, 120, 332, 52) ||
            presentation.SelectConnectionPage.SelectButton.Bounds != new Rectangle(1518, 156, 132, 48))
            throw new InvalidOperationException("The loaded CGOS controls do not match the established layout.");

        return new WeakReference(context);
    }

    internal static string FindDevelopmentManifest()
    {
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var manifest = Path.Combine(directory.FullName, "OasisGo", "OasisGo.Connectors.Cgos.Gui.Module", "bin", configuration, "net8.0", "connector.json");
            if (File.Exists(manifest)) return manifest;
        }
        throw new FileNotFoundException("CGOS development module manifest was not built.");
    }
}
