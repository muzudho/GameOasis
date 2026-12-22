namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using KifuwarabeGo2026.InstallerEngine;

public sealed class ApplicationSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public static string FilePath { get; } = KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.IsIsolated
        ? Path.Combine(KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "application-settings.json") : SharedGuiSettings.FilePath;
    private static readonly KifuwarabeGo2026.GameOasis.Storage.FileCatalogDocumentStore Documents = new();

    public static ApplicationSettings Current { get; private set; } = Load();

    public string LogRootDirectory { get; set; } = GetDefaultLogRootDirectory();

    public string ScreenshotSaveDirectory { get; set; } = GetDefaultScreenshotSaveDirectory();

    public Dictionary<string, string> LastSelectedAppProviderEnginePaths { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Preserve settings owned by older versions or installed applications until their owners migrate them.
    [JsonExtensionData]
    public Dictionary<string, JsonElement> AdditionalSettings { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static void Save(string logRootDirectory)
    {
        var fullPath = Path.GetFullPath(logRootDirectory.Trim());
        Directory.CreateDirectory(fullPath);
        Current.LogRootDirectory = fullPath;
        WriteCurrent();
    }

    public static void SaveScreenshotDirectory(string directory)
    {
        var fullPath = Path.GetFullPath(directory.Trim());
        Directory.CreateDirectory(fullPath);
        Current.ScreenshotSaveDirectory = fullPath;
        WriteCurrent();
    }

    public static void SaveLastSelectedAppProviderEngine(string appId, string executablePath)
    {
        if (string.IsNullOrWhiteSpace(appId)) throw new ArgumentException("App ID is required.", nameof(appId));
        Current.LastSelectedAppProviderEnginePaths[appId.Trim()] = executablePath ?? "";
        WriteCurrent();
    }

    private static ApplicationSettings Load()
    {
        try
        {
            if (Documents.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<ApplicationSettings>(Documents.ReadAllText(FilePath), JsonOptions);
                if (settings is not null && !string.IsNullOrWhiteSpace(settings.LogRootDirectory))
                {
                    settings.LogRootDirectory = Path.GetFullPath(settings.LogRootDirectory);
                    settings.ScreenshotSaveDirectory = NormalizeScreenshotDirectory(settings.ScreenshotSaveDirectory);
                    settings.LastSelectedAppProviderEnginePaths ??= new(StringComparer.OrdinalIgnoreCase);
                    return settings;
                }
            }

            var legacyPath = Path.Combine(AppContext.BaseDirectory, "application-settings.json");
            if (File.Exists(legacyPath))
            {
                var legacy = JsonSerializer.Deserialize<ApplicationSettings>(File.ReadAllText(legacyPath), JsonOptions);
                if (legacy is not null && !string.IsNullOrWhiteSpace(legacy.LogRootDirectory))
                {
                    legacy.LogRootDirectory = Path.GetFullPath(legacy.LogRootDirectory);
                    legacy.ScreenshotSaveDirectory = NormalizeScreenshotDirectory(legacy.ScreenshotSaveDirectory);
                    legacy.LastSelectedAppProviderEnginePaths ??= new(StringComparer.OrdinalIgnoreCase);
                    TryWrite(legacy);
                    return legacy;
                }
            }
        }
        catch (Exception)
        {
            // A damaged settings file must not prevent the application from starting.
        }

        var defaults = new ApplicationSettings();
        TryWrite(defaults);
        return defaults;
    }

    private static void WriteCurrent() => Write(Current);

    private static void Write(ApplicationSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath) ?? AppContext.BaseDirectory);
        Documents.WriteAllText(FilePath, JsonSerializer.Serialize(settings, JsonOptions));
    }

    private static void TryWrite(ApplicationSettings settings)
    {
        try
        {
            Write(settings);
        }
        catch (Exception)
        {
            // Read-only or temporarily unavailable user storage must not prevent startup.
        }
    }

    private static string NormalizeScreenshotDirectory(string? directory) =>
        string.IsNullOrWhiteSpace(directory) ? GetDefaultScreenshotSaveDirectory() : Path.GetFullPath(directory);

    private static string GetDefaultScreenshotSaveDirectory() => SharedGuiSettings.DefaultScreenshotSaveDirectory;

    private static string GetDefaultLogRootDirectory()
    {
        if (KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.IsIsolated)
            return Path.Combine(KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "Logs");
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "KifuwarabeGo2026.slnx")))
                return Path.Combine(directory.FullName, "Logs");
            directory = directory.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "Logs");
    }
}
