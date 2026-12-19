namespace KifuwarabeGo2026.GameOasis.Storage;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;

internal static class ConnectorUpdateSources
{
    private static readonly IReadOnlyDictionary<string, ConnectorUpdateSource> LegacySources = LoadLegacySources();

    public static ConnectorUpdateSource? ForRegistration(ConnectorRegistration registration)
    {
        var source = registration.UpdateSource ?? ConnectorRegistrationCatalog.DefaultBundledRegistrations
            .FirstOrDefault(item => item.Id == registration.Id)?.UpdateSource ?? LegacySources.GetValueOrDefault(registration.Id);
        return IsValid(source) ? source : null;
    }

    public static bool IsValid(ConnectorUpdateSource? source) =>
        source is not null &&
        Regex.IsMatch(source.Repository ?? "", @"\A[A-Za-z0-9_-]{1,39}/[A-Za-z0-9_-][A-Za-z0-9._-]{0,99}\z") &&
        Regex.IsMatch(source.TagPrefix ?? "", @"\A[A-Za-z0-9][A-Za-z0-9._-]{0,79}\z") &&
        Regex.IsMatch(source.PackageName ?? "", @"\A[A-Za-z0-9][A-Za-z0-9._-]{0,79}\z");

    private static IReadOnlyDictionary<string, ConnectorUpdateSource> LoadLegacySources()
    {
        using var stream = typeof(ConnectorUpdateSources).Assembly.GetManifestResourceStream("LegacyConnectorUpdateSources.json")
            ?? throw new InvalidDataException("Missing legacy connector update sources.");
        return JsonSerializer.Deserialize<Dictionary<string, ConnectorUpdateSource>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidDataException("Invalid legacy connector update sources.");
    }
}
