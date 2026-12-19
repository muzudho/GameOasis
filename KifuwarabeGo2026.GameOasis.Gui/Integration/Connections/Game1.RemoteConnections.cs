namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using Microsoft.Xna.Framework;
using KifuwarabeGo2026.GameOasis.Application.Connections;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Domain;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Connections;

public partial class Game1
{
    private readonly RemoteConnectionRegistry _remoteConnections = new();
    private bool _isConnectionsOpen;
    private string _selectedConnection = "";
    private (string Id, string RunId)? _connectionToStop;
    private string _connectionsMessage = "";
    partial void DismissBuiltInConnectorNotifications();
    private void TickRemoteConnections()
    {
        foreach (var module in _connectorModules.Values)
            if (module is global::GameOasis.Shared.Gui.Connectors.IConnectorBackgroundUpdate background)
                background.UpdateConnections();
    }

    private void ReturnToLobbyWithConnections()
    {
        ClearGameServerSelector();
        CloseConnectorModuleViews(); _isConnectionsOpen = false;
        _connectionToStop = null; DismissBuiltInConnectorNotifications();
        _session.ReturnToLobbyKeepingConnections(); _lobbyInput.OpenHome();
        GuiOperationLog.User("Returned to lobby with connections running");
    }
    private void OpenConnections()
    {
        CloseConnectorModuleViews(); _isConnectionsOpen = true; _connectionToStop = null; _connectionsMessage = "";
        var rows = _remoteConnections.Snapshots(); if (!rows.Any(row => row.Id == _selectedConnection)) _selectedConnection = rows.FirstOrDefault()?.Id ?? "";
    }
    private void OpenConnectionView(string id, bool watch)
    {
        _isConnectionsOpen = false; _connectionToStop = null;
        if (!_connectorModules.Values.Any(module => module.OpenConnection(id, watch)))
        { ShowMessage("この接続の画面モジュールを読み込めませんでした。", "コネクター"); return; }
        GuiOperationLog.User("Opened connection view", id + (watch ? "/watch" : "/connection"));
    }

    private void HandleConnectionsClick(Point point)
    {
        var rows = _remoteConnections.Snapshots();
        if (ConnectionSessionsScreen.Back.IsHit(point)) { ReturnToLobbyWithConnections(); return; }
        if (_connectionToStop is { } pending)
        {
            if (ConnectionSessionsScreen.Cancel.IsHit(point)) _connectionToStop = null;
            else if (ConnectionSessionsScreen.Confirm.IsHit(point)) { _connectionToStop = null; _ = StopListedConnection(pending.Id, pending.RunId); }
            return;
        }
        for (var i = 0; i < rows.Count; i++) if (ConnectionSessionsScreen.Row(i).Contains(point)) { _selectedConnection = rows[i].Id; return; }
        var selected = rows.FirstOrDefault(row => row.Id == _selectedConnection); if (selected is null) return;
        if (ConnectionSessionsScreen.Open.IsHit(point)) OpenConnectionView(selected.Id, false);
        else if (ConnectionSessionsScreen.Watch.IsHit(point) && selected.Activity.CanWatch) OpenConnectionView(selected.Id, true);
        else if (ConnectionSessionsScreen.Stop.IsHit(point) && selected.Activity.IsRunning) _connectionToStop = (selected.Id, selected.RunId);
    }
    private async Task StopListedConnection(string id, string runId)
    {
        var stopped = await _remoteConnections.StopAsync(id, runId);
        _connectionsMessage = stopped ? "指定した接続を終了しました。他の接続は続行しています。" : "接続が変更されたか、切断できませんでした。状態を確認してください。";
        GuiOperationLog.User("Requested connection stop", id);
    }
    private void DrawConnections(Point mouse)
    {
        ConnectionSessionsScreen.Draw(_presentationServices!.Stationery, mouse,
            _remoteConnections.Snapshots(), _selectedConnection, _connectionToStop is not null, _connectionsMessage,
            "PID " + Environment.ProcessId + (LobbyDataDirectory.IsIsolated ? " / 別設定" : " / 標準設定"));
    }

    private void StartAnotherLobby()
    {
        if (IsCatalogSaveInProgress) { ShowMessage("設定を保存しています。完了後にもう一度開いてください。", "別のロビー"); return; }
        try { var directory = LobbyProcessLauncher.StartNewLobby(LoadStoredEngineCatalog, _connectorModules.Values.SelectMany(module=>module.ProfileFiles)); GuiOperationLog.User("Started independent lobby", directory); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception or JsonException)
        { ShowMessage(error.Message, "別のロビー"); }
    }
}
