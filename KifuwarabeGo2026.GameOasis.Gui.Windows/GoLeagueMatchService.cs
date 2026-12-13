namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Contracts.Common;
using KifuwarabeGo2026.GameOasis.Gui.Application.Local.Playing;
using KifuwarabeGo2026.GameOasis.Gui.Sgf;
using KifuwarabeGo2026.Reference.MatchRunner.Go;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using KifuwarabeGo2026.Reference.PlayRoomGui.Go;

internal static class GoLeagueMatchService
{
    private const int MoveLimit = 400;

    public static async Task<LeagueGameResult> Play(LeagueGameRequest request, CancellationToken stop)
    {
        static GoPlayerConnectionPlan Connection(string role, LeaguePlayer player) =>
            new(role, player.EntryId, player.Name, player.EntryId, player.Executable,
                player.WorkingDirectory ?? Path.GetDirectoryName(player.Executable)!, player.Arguments, false, "",
                new ContractDocument("application/json", "game-oasis.local-league.engine-options.v1",
                    JsonSerializer.Serialize(player.Options)));

        var plan = new GoPlayRoomLaunchPlan(Guid.NewGuid().ToString("N"), "match", GoPlayRoomActivity.Playing,
            9, 7m, "chinese-area", GoStone.Black, [], TimeSpan.Zero, [],
            [Connection("black", request.First), Connection("white", request.Second)], null);
        var session = new GoLocalMatchSession(plan);
        var record = new GoGameRecord
        {
            GameName = "Game Oasis Local League",
            BoardSize = plan.BoardSize,
            RuleName = "Chinese",
            Komi = plan.Komi,
            BlackPlayerName = request.First.Name,
            WhitePlayerName = request.Second.Name,
            PlayedDate = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };
        try { Directory.CreateDirectory(request.RecordDirectory); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new(null, null, error.Message, FileOperationFailed: true);
        }
        var path = Path.Combine(request.RecordDirectory, "game.sgf");
        LeagueOutcome? outcome = null;
        Exception? saveError = null;

        try
        {
            await using var engine = new GoLocalMatchGtpController(plan);
            await engine.InitializeAsync(stop);
            while (!session.IsGameOver && session.PlayedMoveCount < MoveLimit)
            {
                stop.ThrowIfCancellationRequested();
                var stone = session.CurrentTurn;
                var move = await engine.GenerateMoveAsync(stone, stop);
                switch (move.Kind)
                {
                    case GoLocalMatchActionKind.Play:
                        if (!session.TryPlay(move.Point!.Value))
                            throw new InvalidDataException("エンジンが反則手を返しました。");
                        record.Moves.Add(new(stone, move.Point, ""));
                        break;
                    case GoLocalMatchActionKind.Pass:
                        session.Pass();
                        record.Moves.Add(new(stone, null, ""));
                        break;
                    case GoLocalMatchActionKind.Resign:
                        session.Resign(stone);
                        outcome = stone == GoStone.Black ? LeagueOutcome.SecondWin : LeagueOutcome.FirstWin;
                        record.Result = stone == GoStone.Black ? "W+R" : "B+R";
                        break;
                }
            }
            if (session.ConsecutivePasses == 2 || session.PlayedMoveCount == MoveLimit)
            {
                if (session.PlayedMoveCount == MoveLimit && session.ConsecutivePasses < 2)
                    record.RootComment = "400手到達時点の盤面を中国式で採点しました。";
                var (black, white) = session.ScoreArea();
                var margin = black - white - plan.Komi;
                outcome = margin > 0 ? LeagueOutcome.FirstWin : margin < 0 ? LeagueOutcome.SecondWin : LeagueOutcome.Draw;
                record.Result = margin == 0 ? "0" : (margin > 0 ? "B+" : "W+") + Math.Abs(margin).ToString(CultureInfo.InvariantCulture);
            }

        }
        finally
        {
            try { await File.WriteAllTextAsync(path, SgfGameRecordConverter.ToSgf(record)); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { saveError = error; }
        }
        if (saveError is not null) return new(null, null, saveError.Message, FileOperationFailed: true);
        return new(outcome, path, null);
    }
}
