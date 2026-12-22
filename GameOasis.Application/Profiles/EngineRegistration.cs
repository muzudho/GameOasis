namespace KifuwarabeGo2026.GameOasis.Application.Profiles;

using System.Text.Json.Serialization;
using global::GameOasis.Shared.EngineSelector;

/// <summary>Launch information and positive observations supplied by connectors.</summary>
public class EngineRegistration
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string DisplayName { get; set; } = "New Engine";
    public string ExecutablePath { get; set; } = "";
    [JsonIgnore] public WorkingDirectoryModel WorkingDirectoryModel { get; set; } = WorkingDirectoryModel.Empty;
    [JsonPropertyName("workingDirectory")]
    public string WorkingDirectoryStr { get => WorkingDirectoryModel.Value; set => WorkingDirectoryModel = WorkingDirectoryModel.FromString(value); }
    public string Arguments { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? VerifiedEngineProtocols { get; set; }

    public EngineLaunchConfiguration GetLaunchConfiguration() => new(ExecutablePath, WorkingDirectoryStr, Arguments);

    public IReadOnlyList<string> GetConfirmedProtocols()
    {
        if (VerifiedEngineProtocols is null || GetLaunchConfiguration().GetFingerprint() is not { } fingerprint)
            return [];
        return VerifiedEngineProtocols.Where(pair => pair.Value == fingerprint).Select(pair => pair.Key).ToArray();
    }

    public EngineRegistration ToRegistration()
    {
        var registration = new EngineRegistration();
        CopyRegistrationTo(registration);
        return registration;
    }

    public void CopyRegistrationTo(EngineRegistration target)
    {
        target.Id = Id;
        target.DisplayName = DisplayName;
        target.ExecutablePath = ExecutablePath;
        target.WorkingDirectoryModel = WorkingDirectoryModel;
        target.Arguments = Arguments;
        target.VerifiedEngineProtocols = VerifiedEngineProtocols is null ? null : new(VerifiedEngineProtocols);
    }
}
