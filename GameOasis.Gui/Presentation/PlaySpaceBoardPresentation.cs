namespace KifuwarabeGo2026.GameOasis.Gui.Presentation;

using Microsoft.Xna.Framework;
using KifuwarabeGo2026.GameOasis.Contracts.Common;
using KifuwarabeGo2026.Reference.PlayRoomGui.Common;

/// <summary>Actions available on the current frame of a Protocol G board.</summary>
public readonly record struct BoardActionAvailability(bool CanPlayPoint, bool CanPass, bool CanResign, bool CanClose);

public enum BoardInputKind { None, PlayPoint, Pass, Resign, Close }

public readonly record struct BoardInput(BoardInputKind Kind, Point Point = default);

/// <summary>Each game translates its board model into drawing and semantic user input.</summary>
public interface IPlaySpaceBoardPresentation
{
    void DrawBoard(GuiBoardView board, Point mousePosition, BoardActionAvailability actions, ProtocolError? error);
    BoardInput HitTest(GuiBoardView board, Point virtualMousePosition, BoardActionAvailability actions);
}
