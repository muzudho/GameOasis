namespace KifuwarabeGo2026.InstallerEngine.Platform;

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

[SupportedOSPlatform("windows")]
public static class WindowsLobbyShortcut
{
    public const string Arguments = "--launch-lobby";
    public const string FileName = "Game Oasis.lnk";
    public const string Description = "Game Oasis - Open Lobby";
    public const string IconFileName = "Game-Oasis.ico";
    private const string LegacyFileName = "きふわらべの碁２０２６.lnk";

    public static bool IsInstaller(string target) =>
        string.Equals(Path.GetFileName(target), "KifuwarabeGo2026.Installer.exe", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Path.GetFileName(target), "KifuwarabeGo2026.Launcher.exe", StringComparison.OrdinalIgnoreCase);

    public static string GetIconLocation(string executable)
    {
        var icon = Path.Combine(Path.GetDirectoryName(executable)!, IconFileName);
        // Explorer may still cache the icon for an older EXE installed at the same path.
        return (File.Exists(icon) ? icon : executable) + ",0";
    }

    public static string CreateDesktopShortcut(string desktopDirectory, string executable)
    {
        var path = Path.GetFullPath(Path.Combine(desktopDirectory, FileName));
        executable = Path.GetFullPath(executable);
        Create(path, executable);

        var legacy = Path.Combine(Path.GetDirectoryName(path)!, LegacyFileName);
        if (File.Exists(legacy))
        {
            try
            {
                var type = Type.GetTypeFromProgID("WScript.Shell");
                if (type is null) return path;
                dynamic shell = Activator.CreateInstance(type)!;
                try
                {
                    dynamic old = shell.CreateShortcut(legacy);
                    bool owned;
                    try { owned = MatchesLobbyShortcut((string)old.TargetPath, (string)old.Arguments, executable); }
                    finally { Marshal.FinalReleaseComObject(old); }
                    if (owned) File.Delete(legacy);
                }
                finally { Marshal.FinalReleaseComObject(shell); }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException)
            {
                // The new shortcut has already been verified. A locked legacy link can stay in place.
            }
        }

        return path;
    }

    public static void Create(string path, string executable)
    {
        path = Path.GetFullPath(path);
        executable = Path.GetFullPath(executable);
        if (!string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Expected a Windows .lnk shortcut.");
        if (!File.Exists(executable) || !IsInstaller(executable))
            throw new FileNotFoundException("The installer executable was not found.", executable);
        var type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new PlatformNotSupportedException("Windows Script Host is unavailable.");
        dynamic shell = Activator.CreateInstance(type)!;
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".lnk";
        try
        {
            if (File.Exists(path))
            {
                dynamic old = shell.CreateShortcut(path);
                try
                {
                    // A matching display name is not proof that this is our shortcut.
                    if (!MatchesLobbyShortcut((string)old.TargetPath, (string)old.Arguments, executable))
                        throw new IOException("A different shortcut already exists. Rename it or choose a different location.");
                }
                finally { Marshal.FinalReleaseComObject(old); }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            dynamic link = shell.CreateShortcut(temporary);
            try
            {
                link.TargetPath = executable;
                link.Arguments = Arguments;
                link.WorkingDirectory = Path.GetDirectoryName(executable)!;
                link.Description = Description;
                link.IconLocation = GetIconLocation(executable);
                link.Save();
            }
            finally { Marshal.FinalReleaseComObject(link); }
            dynamic check = shell.CreateShortcut(temporary);
            try
            {
                if (!string.Equals((string)check.TargetPath, executable, StringComparison.OrdinalIgnoreCase) ||
                    (string)check.Arguments != Arguments)
                    throw new IOException("The lobby shortcut could not be verified.");
            }
            finally { Marshal.FinalReleaseComObject(check); }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static bool MatchesLobbyShortcut(string target, string arguments, string executable) =>
        IsInstaller(target) &&
        string.Equals(Path.GetFullPath(target), executable, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(arguments.Trim(), Arguments, StringComparison.Ordinal);
}
