namespace KifuwarabeGo2026.Reference.PlayRoomGui.Common;

using KifuwarabeGo2026.GameOasis.Contracts.Common;

public readonly record struct GuiBoardPoint(int X, int Y);

public sealed record GuiBoardMove(string Player, string Type, GuiBoardPoint? Point, TimeSpan? TimeLeftAfterMove);

public record GuiBoardView(
    GameOasisSessionId SessionId,
    PlaySpaceTypeId PlaySpaceTypeId,
    long Revision,
    int BoardSize,
    IReadOnlyList<GuiBoardPoint> Black,
    IReadOnlyList<GuiBoardPoint> White,
    string NextToPlay,
    bool IsTerminal,
    ContractDocument? Outcome,
    IReadOnlyList<GuiBoardPoint> SetupBlack,
    IReadOnlyList<GuiBoardPoint> SetupWhite,
    IReadOnlyList<GuiBoardMove> MoveHistory,
    TimeSpan? MainTime,
    TimeSpan? BlackTimeLeft,
    TimeSpan? WhiteTimeLeft);
