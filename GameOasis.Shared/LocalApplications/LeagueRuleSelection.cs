namespace GameOasis.Shared.LocalApplications;

/// <summary>Rule selection passed to a supporting match host, independently of engine-specific options.</summary>
public sealed record LeagueRuleSelection(string Mode = "fixed", string StockMode = "random")
{
    public const string ModeOption = "LeagueRuleMode";
    public const string StockModeOption = "LeagueStockMode";
    public const string ReverseOption = "LeagueReverse";

    public bool IsValid() => Mode is "fixed" or "random" or "mixed" &&
        StockMode is "integer" or "percentage" or "random";

    public LeaguePlayer Apply(LeaguePlayer player, bool reverse)
    {
        if (!IsValid()) throw new InvalidDataException("対局ルールの抽選設定が不正です。");
        var options = new Dictionary<string, string>(player.Options, StringComparer.Ordinal)
        {
            [ModeOption] = Mode,
            [StockModeOption] = StockMode,
            [ReverseOption] = reverse ? "true" : "false",
        };
        return player with { Options = options };
    }
}