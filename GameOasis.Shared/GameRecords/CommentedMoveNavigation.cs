namespace GameOasis.Shared.GameRecords;

/// <summary>コメントのある着手を競技共通の手番号で検索します。</summary>
public static class CommentedMoveNavigation
{
    public static int Count<T>(IReadOnlyList<T> moves, Func<T, string?> comment, int maximumMoveNumber = int.MaxValue)
    {
        var count = 0;
        var limit = Math.Min(moves.Count, Math.Max(0, maximumMoveNumber));
        for (var index = 0; index < limit; index++)
            if (!string.IsNullOrWhiteSpace(comment(moves[index]))) count++;
        return count;
    }

    public static int GetOrdinal<T>(IReadOnlyList<T> moves, Func<T, string?> comment,
        int moveNumber, int maximumMoveNumber = int.MaxValue)
    {
        if (moveNumber <= 0 || moveNumber > Math.Min(moves.Count, maximumMoveNumber) ||
            string.IsNullOrWhiteSpace(comment(moves[moveNumber - 1]))) return 0;
        return Count(moves, comment, moveNumber);
    }

    public static int? FindAdjacent<T>(IReadOnlyList<T> moves, Func<T, string?> comment,
        int currentMoveNumber, int direction, int maximumMoveNumber = int.MaxValue)
    {
        if (direction == 0) return null;
        var limit = Math.Min(moves.Count, Math.Max(0, maximumMoveNumber));
        if (direction < 0)
        {
            for (var index = Math.Min(currentMoveNumber - 2, limit - 1); index >= 0; index--)
                if (!string.IsNullOrWhiteSpace(comment(moves[index]))) return index + 1;
        }
        else
        {
            for (var index = Math.Max(0, currentMoveNumber); index < limit; index++)
                if (!string.IsNullOrWhiteSpace(comment(moves[index]))) return index + 1;
        }
        return null;
    }
}
