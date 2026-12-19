namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Storage;

public partial class Game1
{
    private Task<ConnectorRegistration?>? _connectorUpdate;
    private ConnectorRegistration? _connectorUpdateSource;
    partial void OnBuiltInConnectorUpdateFailed(ConnectorRegistration? source);
    private void StartConnectorUpdate(ConnectorRegistration selected)
    {
        if (_connectorUpdate is not null || IsConnectorBusy(selected.Id)) return;
        _connectorUpdateSource = selected;
        _connectorRegistrationMessage = selected.DisplayName + " の更新を確認・ダウンロードしています…";
        _connectorUpdate = Task.Run(async () =>
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            var updater = new ConnectorPackageUpdater(client);
            var latest = await updater.FindLatestAsync(selected).ConfigureAwait(false);
            return latest is null ? null : await updater.InstallAsync(selected, latest, Path.Combine(LobbyDataDirectory.Root, "Connectors", "Packages")).ConfigureAwait(false);
        });
    }
    private void CompleteConnectorUpdate()
    {
        if (_connectorUpdate is not { IsCompleted: true } task) return;
        try
        {
            var installed = task.GetAwaiter().GetResult();
            if (installed is null) _connectorRegistrationMessage = "更新できる安定版はありません。";
            else if (IsConnectorBusy(installed.Id) || !_lobbyGuiController.Connectors!.Registrations.Contains(_connectorUpdateSource!))
                _connectorRegistrationMessage = "接続状態・登録が変更されたため切替を中止しました。接続を終了して再試行してください。";
            else
            {
                SwitchConnectorRegistration(installed);
                _connectorRegistrationMessage = installed.DisplayName + " を v" + installed.Version + " に更新しました。";
                RefreshConnectorRegistration();
            }
        }
        catch (Exception error)
        {
            _connectorRegistrationMessage = "更新できませんでした（登録は保持）：" + error.Message;
            OnBuiltInConnectorUpdateFailed(_connectorUpdateSource);
        }
        finally { _connectorUpdate = null; _connectorUpdateSource = null; }
    }
}
