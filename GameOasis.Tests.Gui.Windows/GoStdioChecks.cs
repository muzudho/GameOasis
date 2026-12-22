namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Windows;

using System;
using System.IO;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Contracts.Common;
using KifuwarabeGo2026.GameOasis.Contracts.PlayRoom;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using KifuwarabeGo2026.Reference.PlayRoomGui.Go;
using KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows;

internal static class GoStdioChecks
{
    public static void Run()
    {
        var plan = new GoPlayRoomLaunchPlan("stdio-test", "match", GoPlayRoomActivity.Playing,
            9, 6.5m, "chinese-area", GoStone.Black, [], TimeSpan.Zero, [], [], null);
        var room = new GoStdioSession(plan);
        Check(!room.SubmitInput(MatchActionKind.Pass), "Input must wait for authoritative state.");
        ContractDocument State(string stones = "[]") => new("application/json", GoStdioSession.StateSchema,
            "{\"version\":1,\"boardSize\":9,\"currentTurn\":\"black\",\"stones\":" + stones + "}");
        room.Update(new(room.SessionId, 0, State()));
        Check(room.CaptureDisplay().Evaluations.Count == 0, "Legacy board updates must work without evaluation fields.");
        Check(room.SubmitInput(MatchActionKind.PlayPoint, 2, 3), "Click must enqueue input.");
        Check(room.View.GetStone(2, 3) == GoStone.Empty, "Input must not mutate authoritative state.");
        Check(!room.SubmitInput(MatchActionKind.Pass), "Only one input may await adjudication.");
        var events = room.ReadEvents(room.SessionId);
        Check(events.Events.Count == 1 && events.Events[0].Action?.Kind == MatchActionKind.PlayPoint &&
            events.Events[0].Action?.X == 2 && events.Events[0].Revision == 0, "Input must retain point and revision.");
        Check(room.ReadEvents(room.SessionId).Events.Count == 0,
            "Polling must drain events.");
        try { room.Update(new(room.SessionId, 0, State())); throw new Exception("Stale revision accepted."); }
        catch (InvalidDataException) { }
        try { room.Update(new(room.SessionId, 1, State("[{\"x\":99,\"y\":0,\"color\":\"black\"}]"))); throw new Exception("Invalid stone accepted."); }
        catch (InvalidDataException) { }
        room.Update(new(room.SessionId, 1, State("[{\"x\":2,\"y\":3,\"color\":\"black\"}]")));
        Check(room.View.GetStone(2, 3) == GoStone.Black, "Only updateState may change displayed stones.");
        Check(room.SubmitInput(MatchActionKind.Pass), "An update must release the pending input.");
        room.ReadEvents(room.SessionId);
        var evaluated = State() with
        {
            Content = """
                {"version":1,"boardSize":9,"currentTurn":"black","stones":[],"moveCount":3,
                 "evaluations":[{"moveNumber":1,"blackWinRate":0.75},{"moveNumber":3,"blackScore":-2.5}]}
                """,
        };
        try
        {
            room.Update(new(room.SessionId, 2, evaluated with { Content = evaluated.Content.Replace("0.75", "1.25") }));
            throw new Exception("Invalid evaluation accepted.");
        }
        catch (InvalidDataException) { }
        room.Update(new(room.SessionId, 2, evaluated));
        var display = room.CaptureDisplay();
        Check(display.Board.PlayedMoveCount == 3 && display.Evaluations.Count == 2 &&
            display.Evaluations[0] == new GoMatchEvaluation(1, 0.75, null) &&
            display.Evaluations[1] == new GoMatchEvaluation(3, null, -2.5),
            "Board and sparse chart samples must come from the same accepted revision.");
        Check(room.SubmitInput(MatchActionKind.Resign), "Resignation must use the same event boundary.");
        room.Close(room.SessionId);
        Check(room.ShouldExit && !room.SubmitInput(MatchActionKind.Pass), "Closed rooms must reject input.");
        Check(room.ReadEvents(room.SessionId).Closed,
            "Window closure must be observable by polling.");
        CheckPostGameReview(plan);
    }

    private static void CheckPostGameReview(GoPlayRoomLaunchPlan plan)
    {
        var room = new GoStdioSession(plan);
        ContractDocument State(int move, bool terminal = false) => new("application/json", GoStdioSession.StateSchema,
            JsonSerializer.Serialize(new
            {
                version = 1,
                boardSize = 9,
                currentTurn = "black",
                gameOver = terminal,
                moveCount = move,
                stones = move == 0
                    ? new[] { new { x = 2, y = 3, color = "black" } }
                    : new[] { new { x = 2, y = 3, color = "white" } },
                evaluations = move == 0
                    ? Array.Empty<object>()
                    : new object[] { new { moveNumber = 1, blackWinRate = 0.6 } },
            }));
        for (var move = 0; move <= 65; move++) room.Update(new(room.SessionId, move, State(move)));
        room.Update(new(room.SessionId, 66, State(65))); // A repeated projection adds no extra step.
        Check(room.Complete(new(room.SessionId, State(65, terminal: true), "black", "resignation") { KeepWindowOpen = true })
            .Status == MatchCompletionStatus.Finished, "Review must preserve the result of the finished match.");
        Check(room.IsReviewing && !room.ShouldExit && !room.ReadEvents(room.SessionId).Closed,
            "The completed window must remain open for review.");
        Check(!room.SubmitInput(MatchActionKind.PlayPoint, 1, 1) && !room.SubmitInput(MatchActionKind.Pass) &&
            !room.SubmitInput(MatchActionKind.Resign), "Review must reject all match actions.");
        foreach (var (offset, expected) in new[] { (0, 65), (-50, 15), (-10, 5), (-1, 4), (1, 5),
                     (10, 15), (50, 65), (1, 65), (int.MinValue, 0), (-1, 0), (1, 1), (int.MaxValue, 65) })
        {
            room.SeekReview(offset);
            var display = room.CaptureDisplay();
            Check(display.Board.PlayedMoveCount == expected &&
                display.Board.GetStone(2, 3) == (expected == 0 ? GoStone.Black : GoStone.White) &&
                display.Evaluations.Count == 1 && display.Evaluations[0].MoveNumber == 1,
                "Review must restore the selected board state and retain the full evaluation history.");
        }
        room.Close(room.SessionId);
        Check(room.ShouldExit && room.ReadEvents(room.SessionId).Closed,
            "Closing review must end the window and notify the polling caller.");
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
