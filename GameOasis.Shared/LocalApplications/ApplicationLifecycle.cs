namespace GameOasis.Shared.LocalApplications;

/// <summary>Persisted references to registered settings. Participants resolve credentials from their own stores.</summary>
public sealed record ApplicationResumeTarget(string Id, string Title, IReadOnlyDictionary<string, string> Selection)
{
    public string Description { get; init; } = "";
}

public sealed record ApplicationLifecycleActivity(ApplicationResumeTarget Target, string Detail,
    bool IsPlaying, bool CanDiscard, string? RemainingTime = null, string? DiscardLabel = null, string? MatchId = null,
    bool CanWait = true);

public enum ApplicationShutdownChoice { Wait, Discard }
public enum ApplicationLifecyclePhase { Pending, Complete, Failed, Cancelled }
public sealed record ApplicationLifecycleProgress(ApplicationLifecyclePhase Phase, string Message, string? RemainingTime = null);

/// <summary>Optional lifecycle capability. Calls occur on the lobby thread; long work is polled.</summary>
public interface IApplicationLifecycleParticipant
{
    IReadOnlyList<ApplicationLifecycleActivity> ActiveActivities();
    IReadOnlyList<ApplicationResumeTarget> Configurations() => [];
    void RestoreConfiguration(ApplicationResumeTarget target) { }
    void BeginShutdown(ApplicationLifecycleActivity activity, ApplicationShutdownChoice choice);
    ApplicationLifecycleProgress ShutdownProgress(string id);
    void BeginResume(ApplicationResumeTarget target);
    ApplicationLifecycleProgress ResumeProgress(string id);
    void CancelResume(string id);
}
