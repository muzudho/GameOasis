namespace KifuwarabeGo2026.GameOasis.Application.Runtime;

public static class LobbyDataDirectory
{
    public const string EnvironmentVariable = "GAMEOASIS_DATA_DIRECTORY";
    public static string InstanceId { get; } = Environment.ProcessId + "-" + Guid.NewGuid().ToString("N")[..8];
    public static bool IsIsolated => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EnvironmentVariable));
    public static string DefaultRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KifuwarabeGo2026");
    public static string Root => IsIsolated ? Path.GetFullPath(Environment.GetEnvironmentVariable(EnvironmentVariable)!) : DefaultRoot;
    public static string ModuleRoot(string legacyProduct, string module) => IsIsolated ? Path.Combine(Root, module) :
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), legacyProduct, module);
    public static void Configure(string[] args)
    {
        var index = Array.IndexOf(args, "--data-directory");
        if (index < 0) return;
        if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1])) throw new ArgumentException("--data-directory requires a path.");
        Environment.SetEnvironmentVariable(EnvironmentVariable, Path.GetFullPath(args[index + 1]));
    }
}
