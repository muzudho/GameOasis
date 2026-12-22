namespace KifuwarabeGo2026.InstallerEngine;

/// <summary>The identity of the GitHub repository that distributes Game Oasis.</summary>
public static class GameOasisReleaseRepository
{
    public static string RepositoryId { get; } = ReadRepositoryId();
    public static string LatestReleaseApiUrl { get; } = $"https://api.github.com/repositories/{RepositoryId}/releases/latest";

    // The browser follows GitHub's rename redirect; automatic updates use the ID instead.
    public const string WebReleasesUrl = "https://github.com/muzudho/KifuwarabeGo2026/releases/latest";

    private static string ReadRepositoryId()
    {
        using var stream = typeof(GameOasisReleaseRepository).Assembly.GetManifestResourceStream("GameOasis.ReleaseRepositoryId.txt")
            ?? throw new InvalidDataException("Game Oasis release repository ID is missing.");
        using var reader = new StreamReader(stream);
        var id = reader.ReadToEnd().Trim();
        if (!long.TryParse(id, out var number) || number <= 0)
            throw new InvalidDataException("Game Oasis release repository ID is invalid.");
        return id;
    }
}
