namespace KifuwarabeGo2026.GameOasis.Application.Profiles;

public static class GtpEngineProfilePolicy
{
    public static GtpEngineProfile Normalize(GtpEngineProfile profile, string baseDirectory)
    {
        baseDirectory = Path.GetFullPath(baseDirectory);
        var normalized = profile.Clone();
        normalized.Id = string.IsNullOrWhiteSpace(normalized.Id) ? Guid.NewGuid().ToString("N") : normalized.Id;
        normalized.DisplayName = string.IsNullOrWhiteSpace(normalized.DisplayName) ? "Unnamed Engine" : normalized.DisplayName.Trim();
        normalized.NormalizeGoDefaults();
        normalized.ExecutablePath = ResolvePath(normalized.ExecutablePath, baseDirectory);
        var executableDirectory = Path.GetDirectoryName(normalized.ExecutablePath);
        normalized.WorkingDirectoryModel = normalized.WorkingDirectoryModel.IsEmpty
            ? WorkingDirectoryModel.FromString(string.IsNullOrEmpty(executableDirectory) ? baseDirectory : executableDirectory)
            : WorkingDirectoryModel.FromString(Path.IsPathFullyQualified(normalized.WorkingDirectoryModel.Value)
                ? normalized.WorkingDirectoryModel.Value : Path.GetFullPath(normalized.WorkingDirectoryModel.Value, baseDirectory));
        normalized.GuiOptions ??= [];
        // Protocol-specific defaults are resolved by the participation adapter, never during registration.
        return normalized;
    }

    private static string ResolvePath(string path, string baseDirectory) =>
        Path.IsPathFullyQualified(path) || !HasDirectoryPart(path) ? path : Path.GetFullPath(Path.Combine(baseDirectory, path));

    public static bool HasDirectoryPart(string path) =>
        path.Contains(Path.DirectorySeparatorChar) || path.Contains(Path.AltDirectorySeparatorChar);
}
