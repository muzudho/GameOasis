namespace KifuwarabeGo2026.GameOasis.Gui;
using System;
using global::GameOasis.Shared.GameServerSelector;
using global::GameOasis.Shared.Gui.GameServerSelector;
using KifuwarabeGo2026.GameOasis.Gui.Application;

public partial class Game1
{
    private GameServerSelectorController? _gameServerSelector;
    private Func<bool>? _gameServerReadOnly;
    partial void CloseBuiltInGameServerEditor();
    partial void EnsureBuiltInGameServerSelector();
    private void ClearGameServerSelector()
    {
        _gameServerSelector = null;
        _gameServerReadOnly = null;
        _gameServerSelectorOwner = null;
    }

    private void OpenGameServerSelector(IGameServerCatalog catalog,string? selectedId,Func<bool> readOnly,Action<GameServerEntry> accept)
    {
        CloseConnectorModuleViews();_isConnectionsOpen=false;_isConnectorRegistrationOpen=false;_isApplicationSettingsOpen=false;
        CloseBuiltInGameServerEditor();_session.ReturnToLobbyKeepingConnections();
        var state=new GameServerSelectorSession(catalog,selectedId){IsReadOnly=readOnly()};
        var controller=new GameServerSelectorController(state);
        controller.Accepted+=entry=>{accept(entry);ClearGameServerSelector();};
        controller.Closed+=()=>{ReturnToLobbyWithConnections();};
        controller.ImportRequested+=()=>
        {
            var path=_fileDialogService.OpenFile(new OpenFileDialogOptions{Title="Import server configuration",Filters=[new FileDialogFilter("JSON configuration",["*.json"])],CheckFileExists=true});
            if(path is not null)state.Import(path);
        };
        _gameServerSelectorOwner=null;_gameServerReadOnly=readOnly;_gameServerSelector=controller;
    }
}
