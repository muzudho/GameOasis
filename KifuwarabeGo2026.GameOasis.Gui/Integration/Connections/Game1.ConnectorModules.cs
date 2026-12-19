namespace KifuwarabeGo2026.GameOasis.Gui;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using global::GameOasis.Shared.EngineSelector;
using global::GameOasis.Shared.Gui.Connectors;
using KifuwarabeGo2026.GameOasis.Application.Connections;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using OasisGo.Connectors.Cgos.Gui;

public partial class Game1
{
    private readonly Dictionary<string,IConnectorGuiModule> _connectorModules = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ModuleLifetime> _connectorModuleLifetimes = new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> _connectorModuleErrors = new(StringComparer.Ordinal);
    private string? _gameServerSelectorOwner;
    private sealed record ModuleLifetime(LoadedConnectorGuiModule Handle, List<string> Connections);
    private IConnectorGuiModule? ActiveConnectorModule => _connectorModules.Values.FirstOrDefault(module=>module.IsOpen);
    private bool IsConnectorModuleOpen => ActiveConnectorModule is not null;
    private IConnectorGuiModule? CgosModule => _lobbyGuiController.Connectors?.Cgos is { } package
        ? _connectorModules.GetValueOrDefault(package.Id) : null;
    private ICgosGuiPresentation? CgosUi => CgosModule as ICgosGuiPresentation;
    private ICgosRuntime? CgosRuntime => CgosUi?.Runtime;
    private ConnectorConnectionState? _connectorConnectionState;
    private ConnectorConnectionState ConnectorConnections => _connectorConnectionState ??= new(_remoteConnections);
    private bool IsSelectedConnectorBusy => _lobbyGuiController.Connectors?.Registrations.ElementAtOrDefault(_connectorSelectedIndex) is { } selected && IsConnectorBusy(selected.Id);
    private bool IsConnectorBusy(string id)
    {
        return ConnectorConnections.IsBusy(id) ||
            (_connectorModules.TryGetValue(id,out var module) && module.IsRunning);
    }


    private void LoadConnectorGuiModules()
    {
        foreach(var package in _lobbyGuiController.Connectors?.Registrations ?? [])
        {
            if(_connectorModules.ContainsKey(package.Id))continue;
            try
            {
                LoadConnectorGuiModule(package);
            }
            catch(Exception error) when(error is not OutOfMemoryException)
            {
                _connectorModuleErrors[package.Id] = "GUI モジュールを読み込めませんでした：" + error.GetType().Name;
            }
        }
    }

    private static LoadedConnectorGuiModule? ReadConnectorGuiModule(ConnectorRegistration package, out string manifestPath)
    {
        var isCgos = package.Id == ConnectorRegistrationCatalog.CgosId;
        manifestPath = package.ManifestPath;
        try
        {
            var handle = string.IsNullOrEmpty(manifestPath) ? null :
                ConnectorGuiModuleLoader.LoadOwned(manifestPath, isCgos ? CgosGuiHost.SharedAssemblies : null);
            if (handle is null && isCgos && FindBundledCgosGuiManifest() is { } bundled)
            {
                manifestPath = bundled;
                handle = ConnectorGuiModuleLoader.LoadOwned(manifestPath, CgosGuiHost.SharedAssemblies);
            }
            if (handle is null || handle.Module.Id == package.Id) return handle;
            handle.Dispose();
            throw new InvalidDataException("Connector GUI identity does not match the registered package.");
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            LogConnectorFailure("Connector GUI load failed", package.Id, manifestPath, error);
            throw;
        }
    }

    private static void LogConnectorFailure(string action, string connectorId, string manifestPath, Exception error)
    {
        var detail = $"connector={connectorId}; manifest={manifestPath}; error={error.GetType().Name}";
        for (Exception? cause = error; cause is not null; cause = cause.InnerException)
        {
            var fileName = cause switch
            {
                FileNotFoundException missing => missing.FileName,
                FileLoadException load => load.FileName,
                _ => null,
            };
            if (string.IsNullOrWhiteSpace(fileName)) continue;
            var field = Path.IsPathFullyQualified(fileName) ? "filePath" : "fileOrAssemblyName";
            detail += $"; cause={cause.GetType().Name}; {field}={fileName}";
            break;
        }
        GuiOperationLog.App(action, detail);
    }

    private static string? FindBundledCgosGuiManifest()
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "Tools", "Cgos", "connector.json");
        if (File.Exists(bundled)) return bundled;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (!File.Exists(Path.Combine(directory.FullName, "KifuwarabeGo2026.slnx"))) continue;
            var development = Path.Combine(directory.FullName, "OasisGo", "OasisGo.Connectors.Cgos.Gui.Module", "bin", configuration, "net8.0", "connector.json");
            if (File.Exists(development)) return development;
        }
        return null;
    }

    private void LoadConnectorGuiModule(ConnectorRegistration package)
    {
        var handle = ReadConnectorGuiModule(package, out var manifestPath);
        if (handle is not null) AttachConnectorGuiModule(package, handle, manifestPath);
    }

    private void AttachConnectorGuiModule(ConnectorRegistration package, LoadedConnectorGuiModule handle, string manifestPath)
    {
        var id = package.Id;
        var lifetime = new ModuleLifetime(handle, []);
        try
        {
            handle.Module.Initialize(CreateConnectorGuiContext(package, lifetime.Connections));
            _connectorModules.Add(id, handle.Module);
            _connectorModuleLifetimes.Add(id, lifetime);
            _connectorModuleErrors.Remove(id);
        }
        catch (Exception error)
        {
            ReleaseConnectorGuiModule(id, lifetime);
            if (error is not OutOfMemoryException)
                LogConnectorFailure("Connector GUI load failed", id, manifestPath, error);
            throw;
        }
    }

    private void UnloadConnectorGuiModule(string id)
    {
        if (!_connectorModuleLifetimes.TryGetValue(id, out var lifetime)) return;
        if (IsConnectorBusy(id)) throw new InvalidOperationException("Connector is still active.");
        _connectorModuleLifetimes.Remove(id);
        _connectorModules.Remove(id);
        ReleaseConnectorGuiModule(id, lifetime);
    }

    private void ReleaseConnectorGuiModule(string id, ModuleLifetime lifetime)
    {
        void Cleanup(Action action)
        {
            try { action(); }
            catch (Exception error) when (error is not OutOfMemoryException)
            { GuiOperationLog.App("Connector GUI cleanup failed", error.GetType().Name); }
        }
        if (_gameServerSelectorOwner == id) ClearGameServerSelector();
        Cleanup(lifetime.Handle.Module.Hide);
        foreach (var slot in lifetime.Connections)
        {
            Cleanup(() => _remoteConnections.Unregister(slot));
            ConnectorConnections.Unbind(id, slot);
        }
        Cleanup(lifetime.Handle.Dispose);
    }

    private void SwitchConnectorRegistration(ConnectorRegistration package)
    {
        var catalog = _lobbyGuiController.Connectors!;
        var previous = catalog.Registrations.FirstOrDefault(item => item.Id == package.Id);
        if (IsConnectorBusy(package.Id)) throw new InvalidOperationException("Connector is still active.");
        var candidate = ReadConnectorGuiModule(package, out var manifestPath);
        try { UnloadConnectorGuiModule(package.Id); }
        catch { candidate?.Dispose(); throw; }
        try
        {
            if (candidate is not null) AttachConnectorGuiModule(package, candidate, manifestPath);
            catalog.Register(package);
            _connectorModuleErrors.Remove(package.Id);
        }
        catch
        {
            UnloadConnectorGuiModule(package.Id);
            if (previous is not null)
            {
                try { LoadConnectorGuiModule(previous); }
                catch (Exception error) when (error is not OutOfMemoryException)
                { _connectorModuleErrors[package.Id] = "以前の GUI モジュールを読み込めませんでした：" + error.GetType().Name; }
            }
            throw;
        }
    }

    private ConnectorGuiContext CreateConnectorGuiContext(ConnectorRegistration package, List<string> connectionIds)
    {
        var registrationId = package.Id;
        return new()
        {
            GetService = type => type == typeof(CgosGuiHost) && registrationId == ConnectorRegistrationCatalog.CgosId
                ? CreateCgosGuiHost() : null,
            Drawing=()=>_presentationServices!.Stationery, DrawBackground=()=>_presentationServices!.Stationery.DrawBackground(), Clipboard=_clipboardService,
            OpenFile=(title,patterns)=>_fileDialogService.OpenFile(new OpenFileDialogOptions {Title=title,Filters=[new FileDialogFilter("Configuration",patterns)],CheckFileExists=true}),
            Engines=()=>_session.GtpEngineProfiles.Select(e=>new ConnectorEngine(e.Id,e.DisplayName,e.ExecutablePath,e.WorkingDirectoryStr,e.Arguments)
                { VerifiedEngineProtocols = EngineProtocolConfirmations.GetVerifiedProtocols(e) }).ToArray(),
            ConfirmEngineProtocol=RememberEngineProtocol,
            Entries=()=>_session.EntryProfiles.Select(e=>new ConnectorEntry(e.Id,e.DisplayName,e.Kind==EntryProfileKind.Computer,e.EngineProfileId,e.GetEngineOptions(remote: true),e.ClientIdentityProfileIds.ToArray())).ToArray(),
            Identities=()=>_session.ClientIdentityProfiles.Select(e=>new ConnectorIdentity(e.Id,e.DisplayName,e.ConnectionProfileId,e.LoginName,e.LoginPass)).ToArray(),
            FindConnector=protocol=>
            {
                var item = _connectorModules.ContainsKey(registrationId)
                    ? _lobbyGuiController.Connectors?.Registrations.FirstOrDefault(item => item.Id == registrationId && item.Protocol == protocol)
                    : package.Protocol == protocol ? package : null;
                if (item is null) return null;
                if (item.ExecutablePath.Length > 0)
                    ValidateRegisteredConnector(item);
                return new(item.Id,item.DisplayName,item.Protocol,item.Transport,item.Version,item.ExecutablePath,item.ManifestPath);
            },
            OpenServerSelector=(catalog, selectedId, readOnly, accept) =>
            {
                OpenGameServerSelector(catalog, selectedId, readOnly, accept);
                _gameServerSelectorOwner = registrationId;
            },
            ReturnToLobby=ReturnToLobbyWithConnections,
            ShowMessage=(message,title)=>ShowMessage(message,title), Log=(message,detail)=>GuiOperationLog.User(message,detail),
            RegisterConnection=(id,activity,stop,dispose)=>
            {
                _remoteConnections.Register(id,()=>
                {
                    var state=activity();return new RemoteConnectionActivity(state.IsRunning,Enum.TryParse<RemoteConnectionPhase>(state.Phase,out var phase)?phase:RemoteConnectionPhase.Error,state.Status,state.MoveNumber,state.CanWatch);
                },stop,dispose);
                connectionIds.Add(id);
                ConnectorConnections.Bind(registrationId,id);
            },
            CanStart=id=>_connectorModules.ContainsKey(registrationId) && _remoteConnections.CanStart(id),
            Started=(id,info)=>{_remoteConnections.Started(id,new(info.Connector,info.Game,info.Destination,info.Entry));}
        };
    }

    private static void ValidateRegisteredConnector(ConnectorRegistration registration)
    {
        var executablePath = Path.GetFullPath(registration.ExecutablePath);
        var manifestPath = Path.Combine(Path.GetDirectoryName(executablePath)!, "connector.json");
        try
        {
            if (!File.Exists(executablePath))
                throw new FileNotFoundException("The registered connector executable was not found.", executablePath);

            var current = KifuwarabeGo2026.GameOasis.Storage.ConnectorManifestFile.LoadForExecutable(executablePath);
            if (current.Id != registration.Id || current.Protocol != registration.Protocol || current.Transport != registration.Transport)
                throw new InvalidDataException("Connector identity changed. Register it again.");
        }
        catch (FileNotFoundException error)
        {
            LogConnectorFailure("Connector file lookup failed", registration.Id, manifestPath, error);
            throw;
        }
    }

    private bool RememberEngineProtocol(string engineId, string protocol, string fingerprint)
    {
        var profile = _session.GtpEngineProfiles.FirstOrDefault(item => item.Id == engineId);
        if (profile is null || profile.GetLaunchConfiguration().GetFingerprint() != fingerprint)
            return false;
        if (EngineProtocolProbe.Protocols.Contains(protocol, StringComparer.OrdinalIgnoreCase) &&
            !EngineProtocolConfirmations.Contains(protocol, fingerprint))
            EngineProtocolConfirmations.Record(protocol, fingerprint);
        if (profile.VerifiedEngineProtocols?.GetValueOrDefault(protocol) == fingerprint)
            return true;

        var updated = profile.Clone();
        (updated.VerifiedEngineProtocols ??= new())[protocol] = fingerprint;
        _lobbyGuiController.SaveGtpEngines(_session.GtpEngineProfiles.Select(item => item == profile ? updated : item));
        profile.VerifiedEngineProtocols = updated.VerifiedEngineProtocols;
        return true;
    }
    private void OpenConnectorModule(string id)
    {
        if(!_connectorModules.TryGetValue(id,out var module))
        {ShowMessage(_connectorModuleErrors.GetValueOrDefault(id,"GUI モジュールを含むコネクターパッケージへ更新してください。"),"コネクター");return;}
        CloseConnectorModuleViews();module.Open();
    }
    private void CloseConnectorModuleViews(){foreach(var module in _connectorModules.Values)module.Hide();}
    private void UpdateConnectorModuleKeyboard(KeyboardState keyboard,GameTime time,bool acceptsInput)
    {foreach(var module in _connectorModules.Values)module.UpdateKeyboard(keyboard,time,acceptsInput && module.IsOpen);}
    private bool TryInputConnectorModuleCharacter(char value)=>ActiveConnectorModule?.TryInputCharacter(value)??false;
}
