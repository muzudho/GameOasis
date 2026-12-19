namespace KifuwarabeGo2026.PlayRoom.Launching;

using KifuwarabeGo2026.GameOasis.Contracts.PlayRoom;

public sealed record PlayRoomProcessRegistration(string GameId, string RoomTypeId, IPlayRoomProcessLauncher Launcher);

/// <summary>Resolves each launch against the currently available play-room registrations.</summary>
public sealed class RegisteredPlayRoomProcessLauncher(Func<IReadOnlyList<PlayRoomProcessRegistration>> registrations)
    : IPlayRoomProcessLauncher
{
    public Task<PlayRoomProcessCompletionResult> LaunchAsync(PlayRoomLaunchRequest request,
        IProgress<PlayRoomProcessReadyNotification>? readyProgress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.Run(async () =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var registration = registrations().FirstOrDefault(item =>
                    item.GameId == request.GameId && item.RoomTypeId == request.RoomTypeId);
                if (registration is not null)
                    return await registration.Launcher.LaunchAsync(request, readyProgress, cancellationToken).ConfigureAwait(false);

                return new PlayRoomProcessCompletionResult(PlayRoomProcessCompletionStatus.StartFailed,
                    request.RequestId, ErrorCode: "play-room-host-not-registered",
                    Message: $"No process Play Room Host is registered for {request.RoomTypeId}/{request.GameId}.");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return new(PlayRoomProcessCompletionStatus.Cancelled, request.RequestId,
                    ErrorCode: "play-room-host-cancelled", Message: "The Play Room Host execution was cancelled.");
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                return new(PlayRoomProcessCompletionStatus.StartFailed, request.RequestId,
                    ErrorCode: "play-room-host-start-failed", Message: error.Message);
            }
        }, CancellationToken.None);
    }
}
