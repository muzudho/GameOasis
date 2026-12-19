namespace KifuwarabeGo2026.GameOasis.Gui;

using System;

internal static class LeagueHourRotation
{
    internal static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    internal static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    internal static int? ResolveStartMinute(string game, int? configuredMinute) =>
        configuredMinute ?? LegacyLocalLeagueGames.Find(game)?.HourlyStartMinute;

    internal static int StartMinute(LeagueReservation reservation) =>
        ResolveStartMinute(reservation.GameKey, reservation.HourlyStartMinute) ??
        throw new ArgumentException("Missing hourly league start minute.", nameof(reservation));

    internal static DateTimeOffset NextSlot(LeagueReservation reservation, DateTimeOffset now) =>
        NextSlot(StartMinute(reservation), now);

    internal static DateTimeOffset NextSlot(int startMinute, DateTimeOffset now)
    {
        var slot = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, startMinute, 0, now.Offset);
        return slot < now ? slot + Interval : slot;
    }
}
