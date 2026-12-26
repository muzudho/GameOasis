namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;

internal sealed record LocalLeagueSetup(int SchemaVersion, string Game, bool Reverse, string[] EntryIds, DateTimeOffset SavedAt, int? IntervalMinutes = null, int JitterSeconds = 0, bool RotatingHour = false)
{
    internal const int Version = 2;
    public LeagueRuleSelection? RuleSelection { get; init; }
}

internal sealed class LocalLeagueSetupStore(string directory)
{
    internal string Save(string? previousPath, string game, bool reverse, IEnumerable<string> entryIds, int intervalMinutes, int jitterSeconds, bool rotatingHour = false, LeagueRuleSelection? ruleSelection = null)
    {
        Directory.CreateDirectory(directory);
        var now = DateTimeOffset.Now;
        var path = previousPath ?? Path.Combine(directory, now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".json");
        LocalLeague.Write(path, new LocalLeagueSetup(LocalLeagueSetup.Version, game, reverse, entryIds.ToArray(), now, intervalMinutes, jitterSeconds, rotatingHour)
        { RuleSelection = ruleSelection });
        return path;
    }

    internal LocalLeagueSetup[] Load(IReadOnlyList<LocalApplicationEntry>? entries = null)
    {
        if (!Directory.Exists(directory)) return [];
        var legacyIds = (entries ?? []).Where(entry => entry.LegacyLeagueEntryId is not null)
            .ToDictionary(entry => entry.LegacyLeagueEntryId!, entry => entry.Id, StringComparer.Ordinal);
        var setups = new List<LocalLeagueSetup>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.json"))
        {
            try
            {
                var setup = LocalLeague.Read<LocalLeagueSetup>(path);
                if (setup.SchemaVersion == 1 && setup.EntryIds is not null && setup.EntryIds.All(id => id is not null))
                    setup = setup with
                    {
                        SchemaVersion = LocalLeagueSetup.Version,
                        EntryIds = setup.EntryIds.Select(id => legacyIds.GetValueOrDefault(id, id)).ToArray(),
                    };
                if (setup.SchemaVersion == LocalLeagueSetup.Version && !string.IsNullOrWhiteSpace(setup.Game) &&
                    setup.EntryIds is not null && setup.EntryIds.All(id => !string.IsNullOrWhiteSpace(id)) &&
                    setup.EntryIds.Distinct(StringComparer.Ordinal).Count() == setup.EntryIds.Length &&
                    (setup.RuleSelection is null || setup.RuleSelection.IsValid()))
                    setups.Add(setup);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return setups.OrderByDescending(setup => setup.SavedAt).ToArray();
    }
}
