namespace KifuwarabeGo2026.GameOasis.Application.Runtime;

using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;

public sealed record ApplicationResumeItem(string ParticipantId, ApplicationResumeTarget Target)
{
    public bool AutoResume { get; init; } = true;
}
public sealed record ApplicationResumeDocument(int SchemaVersion, bool Ready, ApplicationResumeItem[] Items);

/// <summary>The profile-specific restart journal is published atomically and only restored after a clean stop.</summary>
public sealed class ApplicationResumeStore(string directory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public string PathName => Path.Combine(directory, "application-resume.json");

    public FileStream? TryAcquire()
    {
        Directory.CreateDirectory(directory);
        try { return new FileStream(Path.Combine(directory, "application-resume.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33) { return null; }
    }

    public ApplicationResumeDocument? Read()
    {
        if (!File.Exists(PathName)) return null;
        using var stream = File.OpenRead(PathName);
        var document = JsonSerializer.Deserialize<ApplicationResumeDocument>(stream, Json);
        if (document is not { SchemaVersion: 1, Items: not null } ||
            document.Items.Any(item => item is null || string.IsNullOrWhiteSpace(item.ParticipantId) || string.IsNullOrWhiteSpace(item.Target?.Id) || item.Target.Selection is null) ||
            document.Items.Select(item => (item.ParticipantId, item.Target.Id)).Distinct().Count() != document.Items.Length)
            throw new InvalidDataException("Invalid application restart journal.");
        return document;
    }

    public void Write(bool ready, IEnumerable<ApplicationResumeItem> items)
    {
        Directory.CreateDirectory(directory);
        var temporary = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new ApplicationResumeDocument(1, ready, items.ToArray()), Json);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, PathName, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
