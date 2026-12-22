namespace KifuwarabeGo2026.GameOasis.Application.Connections;

/// <summary>Associates each connection slot with the connector registration that owns it.</summary>
public sealed class ConnectorConnectionState(RemoteConnectionRegistry connections)
{
    private readonly Dictionary<string, string> owners = new(StringComparer.Ordinal);
    public void Bind(string connectorId, string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        if (owners.TryGetValue(connectionId, out var owner) && owner != connectorId)
            throw new ArgumentException("Connection already belongs to another connector.");
        owners[connectionId] = connectorId;
    }
    public bool IsBusy(string connectorId) => owners.Any(pair => pair.Value == connectorId && connections.IsBusy(pair.Key));

    public void Unbind(string connectorId, string connectionId)
    {
        if (owners.TryGetValue(connectionId, out var owner) && owner == connectorId)
            owners.Remove(connectionId);
    }
}
