namespace KifuwarabeGo2026.GameOasis.Application.Profiles;

using global::GameOasis.Shared.EngineSelector;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;

/// <summary>Positive checks shared by the lobby and independent application processes.</summary>
public static class EngineProtocolConfirmations
{
    public static bool Contains(string protocol, string? fingerprint) =>
        ReceiptPath(protocol, fingerprint) is { } path && File.Exists(path);

    public static void Record(string protocol, string fingerprint)
    {
        var path = ReceiptPath(protocol, fingerprint) ?? throw new ArgumentException("Invalid protocol or fingerprint.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Each fingerprint has its own file, so concurrent checks never replace the engine catalog.
        using var receipt = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
    }

    public static Dictionary<string, string>? GetVerifiedProtocols(EngineRegistration engine) =>
        GetVerifiedProtocols(engine, engine.GetLaunchConfiguration().GetFingerprint());

    public static Dictionary<string, string>? GetVerifiedProtocols(EngineRegistration engine, string? fingerprint)
    {
        var verified = engine.VerifiedEngineProtocols is { } existing ? new Dictionary<string, string>(existing) : null;
        if (fingerprint is null) return verified;
        foreach (var protocol in ReadProtocolIds())
            if (Contains(protocol, fingerprint)) (verified ??= new())[protocol] = fingerprint;
        return verified;
    }

    private static string? ReceiptPath(string protocol, string? fingerprint)
    {
        protocol = protocol.ToLowerInvariant();
        return LocalApplicationEngineProtocolService.IsValidProtocolId(protocol) &&
            (fingerprint == "random" || fingerprint is { Length: 64 } && fingerprint.All(Uri.IsHexDigit))
            ? Path.Combine(LobbyDataDirectory.Root, "GtpEngines", "ProtocolConfirmations", protocol, fingerprint!)
            : null;
    }

    private static IEnumerable<string> ReadProtocolIds()
    {
        var root = Path.Combine(LobbyDataDirectory.Root, "GtpEngines", "ProtocolConfirmations");
        try { return Directory.GetDirectories(root).Select(Path.GetFileName).OfType<string>(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return []; }
    }
}
