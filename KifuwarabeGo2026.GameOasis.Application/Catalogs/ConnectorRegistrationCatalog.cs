namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using global::GameOasis.Shared.GameRecords;

public sealed record ConnectorUpdateSource(string Repository, string TagPrefix, string PackageName);

public sealed record ConnectorRegistration(string Id, string DisplayName, string Protocol)
{
    public string Version { get; init; } = "1.0.0";
    public string Transport { get; init; } = $"game-oasis.{Protocol?.ToLowerInvariant()}-stdio.v1";
    public string ExecutablePath { get; init; } = "";
    public string ManifestPath { get; init; } = "";
    public ConnectorUpdateSource? UpdateSource { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GameRecordFolderSource? GameRecordFolders { get; init; }
    public string? GameRecordFolderKey { get; init; }
    public string? LogFolder { get; init; }
}

public interface IConnectorRegistrationStore
{
    // null means first use; an empty list means the user removed every registration.
    IReadOnlyList<ConnectorRegistration>? Load();
    void Save(IReadOnlyList<ConnectorRegistration> registrations);
}

/// <summary>Installed connector registrations, independent of server profiles and credentials.</summary>
public sealed class ConnectorRegistrationCatalog
{
    private readonly IConnectorRegistrationStore _store;
    public IReadOnlyList<ConnectorRegistration> Registrations { get; private set; }
    public IReadOnlyList<ConnectorRegistration> BundledRegistrations { get; }
    public ConnectorRegistration? NextBundledRegistration => BundledRegistrations.FirstOrDefault(IsBundledAvailable);

    public IReadOnlyList<string> GetLogFolders(string logRoot) => Registrations
        .Select(item => (Registration: item, Folder: item.LogFolder ?? BundledRegistrations.FirstOrDefault(bundled => bundled.Id == item.Id)?.LogFolder))
        .Where(item => IsValidLogFolder(item.Folder))
        .Select(item => item.Registration.DisplayName + "  " + Path.Combine(logRoot, item.Folder!))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public static bool IsValidLogFolder(string? folder) => folder is not null &&
        System.Text.RegularExpressions.Regex.IsMatch(folder, @"\A[A-Za-z0-9][A-Za-z0-9._-]{0,127}\z");

    public void Register(ConnectorRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        if (string.IsNullOrWhiteSpace(registration.Id) || string.IsNullOrWhiteSpace(registration.DisplayName))
            throw new ArgumentException("Connector ID and name are required.");
        registration = WithBundledDefaults(registration);
        var exists = Registrations.Any(item => item.Id == registration.Id);
        Commit(exists ? Registrations.Select(item => item.Id == registration.Id ? registration : item).ToArray()
            : Registrations.Append(registration).ToArray());
    }

    public ConnectorRegistrationCatalog(IConnectorRegistrationStore store)
        : this(store, []) { }

    public ConnectorRegistrationCatalog(IConnectorRegistrationStore store, IEnumerable<ConnectorRegistration> bundledRegistrations)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        BundledRegistrations = Array.AsReadOnly(bundledRegistrations.ToArray());
        var loaded = store.Load();
        Registrations = Array.AsReadOnly((loaded ?? BundledRegistrations).Select(WithBundledDefaults).ToArray());
        if (loaded is null) store.Save(Registrations);
    }

    private ConnectorRegistration WithBundledDefaults(ConnectorRegistration registration)
    {
        var definition = BundledRegistrations.FirstOrDefault(item => item.Id == registration.Id && item.Protocol == registration.Protocol && item.Transport == registration.Transport);
        return definition is null ? registration : registration with
        {
            UpdateSource = registration.UpdateSource ?? definition.UpdateSource,
            LogFolder = registration.LogFolder ?? definition.LogFolder,
        };
    }

    private bool IsBundledAvailable(ConnectorRegistration bundled) => !Registrations.Any(item =>
        item.Id == bundled.Id || item.Protocol == bundled.Protocol && item.Transport == bundled.Transport);

    public void AddBundled(string id)
    {
        var bundled = BundledRegistrations.FirstOrDefault(item => item.Id == id);
        if (bundled is not null && IsBundledAvailable(bundled)) Register(bundled);
    }

    public void Remove(string id)
    {
        if (!Registrations.Any(item => item.Id == id)) return;
        Commit(Registrations.Where(item => item.Id != id).ToArray());
    }

    private void Commit(ConnectorRegistration[] registrations)
    {
        _store.Save(registrations); // Keep in-memory state unchanged if saving fails.
        Registrations = Array.AsReadOnly(registrations);
    }
}
