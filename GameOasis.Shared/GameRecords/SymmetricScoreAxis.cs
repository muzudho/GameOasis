namespace GameOasis.Shared.GameRecords;

/// <summary>評価値チャートの上下対称の軸範囲を求めます。</summary>
public static class SymmetricScoreAxis
{
    public static double CalculateMaximum(IEnumerable<double?> scores, double minimumMaximum, double roundingUnit)
    {
        if (!double.IsFinite(minimumMaximum) || minimumMaximum <= 0)
            throw new ArgumentOutOfRangeException(nameof(minimumMaximum));
        if (!double.IsFinite(roundingUnit) || roundingUnit <= 0)
            throw new ArgumentOutOfRangeException(nameof(roundingUnit));
        var maximum = 0.0;
        foreach (var value in scores)
        {
            if (value is not { } score || !double.IsFinite(score)) continue;
            maximum = Math.Max(maximum, Math.Abs(score));
        }
        if (maximum <= minimumMaximum) return minimumMaximum;
        var padded = maximum * 1.05;
        var rounded = Math.Ceiling(padded / roundingUnit) * roundingUnit;
        return double.IsFinite(rounded) ? rounded : maximum;
    }
}
