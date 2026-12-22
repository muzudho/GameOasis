namespace KifuwarabeGo2026.GameOasis.Gui.Application.GameOasis;

using KifuwarabeGo2026.GameOasis.Concierge;
using KifuwarabeGo2026.GameOasis.Contracts.Common;
using KifuwarabeGo2026.Reference.PlayRoomGui.Common;
using KifuwarabeGo2026.GameOasis.Contracts.ProtocolG;
using KifuwarabeGo2026.GameOasis.Contracts.ProtocolS;
using System.Collections.Generic;
using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>プレイスペースが提供するプロトコルとGUI用の変換処理を登録します。</summary>
public sealed record GameOasisPlaySpaceRegistration(
    IPlaySpaceProtocol Protocol,
    IGameBoardActionAdapter? Actions = null,
    Func<GuiGameSnapshot, ProtocolResponse<GuiBoardView>>? ProjectBoard = null,
    ContractDocument? QuickStartConfiguration = null);

/// <summary>登録されたプレイスペースへの共通GUI接続を構成します。</summary>
public sealed class GameOasisGuiComposition : IDisposable
{
    private GameOasisGuiComposition(GameOasisConcierge concierge, GameOasisGuiClient client,
        IReadOnlyDictionary<PlaySpaceTypeId, GameOasisPlaySpaceRegistration> registrations,
        GameBoardActionAdapters actionAdapters)
    {
        Concierge = concierge;
        Client = client;
        _registrations = registrations;
        BoardController = new(client, actionAdapters, ProjectBoard);
        PlayingBridge = new(BoardController);
        PlayerCoordinator = new(concierge);
        GameMasterCoordinator = new(concierge, PlayerCoordinator);
        HumanGameMaster = new();
        HumanGameMasterParticipation = new(GameMasterCoordinator, HumanGameMaster, client);
        PlayerParticipation = new(PlayerCoordinator, client);
        PlayerParticipationBridge = new(PlayerParticipation, BoardController);
        SecondaryPlayerParticipationBridge = new(PlayerParticipation, BoardController);
        LocalMatchLifecycle = new(BoardController);
    }

    private readonly IReadOnlyDictionary<PlaySpaceTypeId, GameOasisPlaySpaceRegistration> _registrations;

    public bool TryGetQuickStartConfiguration(PlaySpaceTypeId typeId, out ContractDocument configuration)
    {
        configuration = _registrations.TryGetValue(typeId, out var registration)
            ? registration.QuickStartConfiguration!
            : null!;
        return configuration is not null;
    }

    private ProtocolResponse<GuiBoardView> ProjectBoard(GuiGameSnapshot snapshot)
    {
        if (_registrations.TryGetValue(snapshot.PlaySpaceTypeId, out var registration) && registration.ProjectBoard is { } project)
            return project(snapshot);
        return ProtocolResponse<GuiBoardView>.Failure(new("unsupported-gui-state",
            $"Play-space '{snapshot.PlaySpaceTypeId}' has no GUI board projection."));
    }

    public GameOasisConcierge Concierge { get; }
    public GameOasisGuiClient Client { get; }
    public GameOasisBoardController BoardController { get; }
    public GameOasisPlayingBridge PlayingBridge { get; }
    public GameOasisPlayerCoordinator PlayerCoordinator { get; }
    public GameOasisGameMasterCoordinator GameMasterCoordinator { get; }
    public HumanGameMasterProtocol HumanGameMaster { get; }
    public GameOasisHumanGameMasterParticipation HumanGameMasterParticipation { get; }
    public GameOasisPlayerParticipation PlayerParticipation { get; }
    public GameOasisPlayerParticipationBridge PlayerParticipationBridge { get; }
    public GameOasisPlayerParticipationBridge SecondaryPlayerParticipationBridge { get; }
    public LocalMatchGameOasisLifecycle LocalMatchLifecycle { get; }

    public ProtocolResponse<GuiBoardView> GetActiveBoard()
    {
        return BoardController.GetBoard();
    }

    public void Dispose()
    {
        LocalMatchLifecycle.Dispose();
        PlayerParticipationBridge.Dispose();
        SecondaryPlayerParticipationBridge.Dispose();
        PlayingBridge.Dispose();
    }

    public static async ValueTask<GameOasisGuiComposition> CreateAsync(
        IEnumerable<GameOasisPlaySpaceRegistration> playSpaces, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playSpaces);
        var concierge = new GameOasisConcierge();
        var registrations = new Dictionary<PlaySpaceTypeId, GameOasisPlaySpaceRegistration>();
        var actionAdapters = new List<IGameBoardActionAdapter>();
        foreach (var registration in playSpaces)
        {
            var response = await concierge.RegisterPlaySpaceAsync(registration.Protocol, cancellationToken);
            Require(response);
            var typeId = response.Value!.Descriptor.TypeId;
            registrations.Add(typeId, registration);
            if (registration.Actions is { } actions)
            {
                if (actions.PlaySpaceTypeId != typeId)
                    throw new InvalidOperationException($"The GUI action adapter does not match play-space '{typeId}'.");
                actionAdapters.Add(actions);
            }
        }

        var client = new GameOasisGuiClient(new GameOasisGuiProtocol(concierge));
        Require(await client.InitializeAsync(cancellationToken));
        var composition = new GameOasisGuiComposition(concierge, client, registrations, new GameBoardActionAdapters(actionAdapters));
        Require(await composition.GameMasterCoordinator.RegisterGameMasterAsync(composition.HumanGameMaster, cancellationToken));
        return composition;
    }

    private static void Require<T>(ProtocolResponse<T> response)
    {
        if (!response.IsSuccess)
            throw new InvalidOperationException($"Game Oasis GUI composition failed: {response.Error?.Code} {response.Error?.Message}");
    }
}
