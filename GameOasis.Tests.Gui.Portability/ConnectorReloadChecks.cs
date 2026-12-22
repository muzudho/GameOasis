namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;
using global::GameOasis.Shared.Connectors;
using global::GameOasis.Shared.Gui.Connectors;
using KifuwarabeGo2026.GameOasis.Application.Connections;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

internal static class ConnectorReloadChecks
{
    public static void Run(string? manifest = null)
    {
        if (manifest is not null)
        {
            CheckReload(Path.GetFullPath(manifest), false);
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "connector-reload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source = typeof(ReloadFixtureModule).Assembly.Location;
            var fileName = Path.GetFileName(source);
            File.Copy(source, Path.Combine(root, fileName));
            var path = Path.Combine(root, "connector.json");
            File.WriteAllText(path, JsonSerializer.Serialize(new { guiModule = new
            {
                apiVersion = 1, assembly = fileName, type = typeof(ReloadFixtureModule).FullName
            } }));
            CheckReload(path, true);
        }
        finally
        {
            // Only these two files were created in the temporary directory.
            File.Delete(Path.Combine(root, "connector.json"));
            File.Delete(Path.Combine(root, Path.GetFileName(typeof(ReloadFixtureModule).Assembly.Location)));
            Directory.Delete(root);
        }
    }

    private static void CheckReload(string manifest, bool checkDispose)
    {
        using var connections = new RemoteConnectionRegistry();
        var first = LoadAndRelease(manifest, connections, checkDispose);
        AssertCollected(first);
        AssertCollected(LoadAndRelease(manifest, connections, checkDispose));
        Console.WriteLine("PASS: connector callbacks removed and GUI unloaded and reloaded");
    }

    private static void AssertCollected(WeakReference context)
    {
        for (var attempt = 0; context.IsAlive && attempt < 10; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        if (context.IsAlive) throw new InvalidOperationException("The connector DLL remained rooted after release.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference LoadAndRelease(string manifest, RemoteConnectionRegistry connections, bool checkDispose)
    {
        var handle = ConnectorGuiModuleLoader.LoadOwned(manifest) ?? throw new InvalidOperationException("Expected a GUI module.");
        var module = handle.Module;
        var context = AssemblyLoadContext.GetLoadContext(module.GetType().Assembly)!;
        if (!context.IsCollectible) throw new InvalidOperationException("Connector context must be collectible.");
        var slots = new List<string>();
        module.Initialize(new ConnectorGuiContext
        {
            Drawing = () => throw new InvalidOperationException("The fixture is headless."),
            DrawBackground = () => { }, Clipboard = null!, OpenFile = (_, _) => null,
            Engines = () => [], Entries = () => [], Identities = () => [], FindConnector = _ => null,
            OpenServerSelector = (_, _, _, _) => { }, ReturnToLobby = () => { },
            ShowMessage = (_, _) => { }, Log = (_, _) => { },
            RegisterConnection = (id, activity, stop, dispose) =>
            {
                connections.Register(id, () => new(activity().IsRunning, RemoteConnectionPhase.Ready, ""), stop, dispose);
                slots.Add(id);
            },
            CanStart = connections.CanStart, Started = (_, _) => { }
        });
        if (slots.Count == 0) throw new InvalidOperationException("Expected a connection callback to be registered.");
        module.Hide();
        foreach (var id in slots) connections.Unregister(id);
        handle.Dispose();
        if (checkDispose && module.Caption != "disposed") throw new InvalidOperationException("Module disposal was skipped.");
        return new WeakReference(context);
    }
}

public sealed class ReloadFixtureModule : IConnectorGuiModule, IDisposable
{
    public string Id => "reload-fixture";
    public string Title => "Reload fixture";
    public string Caption { get; private set; } = "";
    public bool IsOpen => false;
    public bool IsRunning => false;
    public string ScreenPath => "";
    public string Breadcrumb => "";
    public IReadOnlyList<ConnectorProfileFile> ProfileFiles => [];
    public void Initialize(ConnectorGuiContext context) =>
        context.RegisterConnection("reload-fixture", () => new(IsRunning, "Ready", Caption),
            () => System.Threading.Tasks.Task.CompletedTask, () => { });
    public void Open() { }
    public void Hide() { }
    public bool OpenConnection(string connectionId, bool watch) => false;
    public void Click(Point virtualPoint) { }
    public void Draw(Point physicalMouse) { }
    public void UpdateKeyboard(KeyboardState keyboard, GameTime time, bool acceptsInput) { }
    public bool TryInputCharacter(char value) => false;
    public void Dispose() => Caption = "disposed";
}
