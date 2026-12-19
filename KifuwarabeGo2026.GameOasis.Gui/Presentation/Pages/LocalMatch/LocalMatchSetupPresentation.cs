namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.LocalMatch;

using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.RandomSeedRow;
using KifuwarabeGo2026.Reference.PlayDomain.Go;

/// <summary>Game Oasis の対局セッションを Oasis Go の設定画面に接続します。</summary>
internal static class LocalMatchSetupPresentation
{
    public static LocalMatchSetupView Create(GoAppSession session) => new(
        session.TournamentDisplayName, session.RuleKind.ToString(), session.BoardSize, session.Komi, session.MoveLimit,
        session.HasReviewGameRecord, session.IsLocalMatchStarting, session.IsLocalMatchProcessRunning,
        session.CanStartPlaying, CreatePlayer(session, GoStone.Black), CreatePlayer(session, GoStone.White),
        CreateRandomSeeds(session));

    public static LocalMatchPlayerView CreatePlayer(GoAppSession session, GoStone stone)
    {
        var player = session.GetSelectedEntryProfile(stone);
        return new(player?.DisplayName ?? "SELECT PLAYER",
            player is null ? null : player.Kind == EntryProfileKind.Computer,
            session.GetLocalMatchHandleDraft(stone), session.ActiveLocalMatchHandleStone == stone,
            session.LocalMatchHandleSelectionStart, session.LocalMatchHandleSelectionLength,
            session.LocalMatchHandleCaretIndex);
    }

    private static RandomSeedRowModel CreateRandomSeeds(GoAppSession session) => new(
        false, "",
        session.SupportsLocalMatchRandomSeed(GoStone.Black), session.GetLocalMatchRandomSeedText(GoStone.Black),
        session.SupportsLocalMatchRandomSeed(GoStone.White), session.GetLocalMatchRandomSeedText(GoStone.White));
}
