namespace KifuwarabeGo2026.GameOasis.Application.Profiles;

public static class EngineRegistrationPolicy
{
    public static void Normalize(EngineRegistration registration, string baseDirectory)
    {
        baseDirectory = Path.GetFullPath(baseDirectory);
        registration.Id = string.IsNullOrWhiteSpace(registration.Id) ? Guid.NewGuid().ToString("N") : registration.Id;
        registration.DisplayName = string.IsNullOrWhiteSpace(registration.DisplayName) ? "Unnamed Engine" : registration.DisplayName.Trim();
        registration.ExecutablePath = Path.IsPathFullyQualified(registration.ExecutablePath) || !HasDirectoryPart(registration.ExecutablePath)
            ? registration.ExecutablePath : Path.GetFullPath(Path.Combine(baseDirectory, registration.ExecutablePath));
        var executableDirectory = Path.GetDirectoryName(registration.ExecutablePath);
        registration.WorkingDirectoryModel = registration.WorkingDirectoryModel.IsEmpty
            ? WorkingDirectoryModel.FromString(string.IsNullOrEmpty(executableDirectory) ? baseDirectory : executableDirectory)
            : WorkingDirectoryModel.FromString(Path.IsPathFullyQualified(registration.WorkingDirectoryModel.Value)
                ? registration.WorkingDirectoryModel.Value : Path.GetFullPath(registration.WorkingDirectoryModel.Value, baseDirectory));
    }

    public static bool HasDirectoryPart(string path) =>
        path.Contains(Path.DirectorySeparatorChar) || path.Contains(Path.AltDirectorySeparatorChar);
}
