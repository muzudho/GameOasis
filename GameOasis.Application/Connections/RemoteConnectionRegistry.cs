namespace KifuwarabeGo2026.GameOasis.Application.Connections;

public enum RemoteConnectionPhase { Ready, Waiting, Playing, Stopping, Finished, Disconnected, Error, Reconnecting }
public sealed record RemoteConnectionInfo(string Connector, string Game, string Destination, string Entry);
public sealed record RemoteConnectionActivity(bool IsRunning, RemoteConnectionPhase Phase, string Status, int MoveNumber = 0, bool CanWatch = false);
public sealed record RemoteConnectionSnapshot(string Id, string RunId, RemoteConnectionInfo Info, RemoteConnectionActivity Activity, DateTimeOffset StartedAt);

/// <summary>Owns connection lifetimes independently of whichever screen is visible.</summary>
public sealed class RemoteConnectionRegistry : IDisposable
{
    private readonly Dictionary<string, Slot> _slots = new(StringComparer.Ordinal);
    private bool _disposed;
    public void Register(string id, Func<RemoteConnectionActivity> activity, Func<Task> stop, Action dispose)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_slots.TryAdd(id, new(activity, stop, dispose))) throw new ArgumentException("Duplicate connection ID.");
    }
    public bool IsBusy(string id) => _slots.TryGetValue(id,out var slot) &&
        (slot.StopTask is { IsCompleted: false } || slot.Activity().IsRunning);

    public void Unregister(string id)
    {
        if (IsBusy(id)) throw new InvalidOperationException("Connection is still active.");
        if (_slots.Remove(id, out var slot)) slot.Dispose();
    }
    public bool CanStart(string id) => !_disposed && _slots.TryGetValue(id, out var slot) && slot.StopTask is not { IsCompleted: false } && !slot.Activity().IsRunning;
    public string Started(string id, RemoteConnectionInfo info)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var slot = _slots[id];
        if (slot.StopTask is { IsCompleted: false }) throw new InvalidOperationException("Connection is still stopping.");
        slot.Info = info; slot.RunId = Guid.NewGuid().ToString("N"); slot.StartedAt = DateTimeOffset.UtcNow; slot.StopError = null;
        return slot.RunId;
    }
    public IReadOnlyList<RemoteConnectionSnapshot> Snapshots() => _slots.Where(pair => pair.Value.Info is not null).Select(pair =>
    {
        var slot = pair.Value; var activity = slot.Activity();
        if (slot.StopTask is { IsCompleted: false }) activity = activity with { Phase = RemoteConnectionPhase.Stopping, Status = "停止中" };
        if (slot.StopError is { } error) activity = activity with { Phase = RemoteConnectionPhase.Error, Status = error };
        return new RemoteConnectionSnapshot(pair.Key, slot.RunId, slot.Info!, activity, slot.StartedAt);
    }).OrderBy(snapshot => snapshot.StartedAt).ToArray();

    public Task<bool> StopAsync(string id, string expectedRunId)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_slots.TryGetValue(id, out var slot) || slot.Info is null || slot.RunId != expectedRunId) return Task.FromResult(false);
        if (slot.StopTask is { IsCompleted: false }) return slot.StopTask;
        return slot.StopTask = StopCore(slot);
    }
    private static async Task<bool> StopCore(Slot slot)
    {
        try { await slot.Stop().ConfigureAwait(false); slot.StopError = null; return true; }
        catch (Exception error) { slot.StopError = "切断できませんでした：" + error.GetType().Name; return false; }
    }
    public void Dispose()
    {
        if (_disposed) return; _disposed = true;
        foreach (var slot in _slots.Values)
            try { slot.Dispose(); } catch (Exception error) { slot.StopError = error.GetType().Name; }
        _slots.Clear();
    }
    private sealed class Slot(Func<RemoteConnectionActivity> activity, Func<Task> stop, Action dispose)
    {
        public Func<RemoteConnectionActivity> Activity { get; } = activity;
        public Func<Task> Stop { get; } = stop;
        public Action Dispose { get; } = dispose;
        public RemoteConnectionInfo? Info;
        public string RunId = "";
        public DateTimeOffset StartedAt;
        public Task<bool>? StopTask;
        public string? StopError;
    }
}
