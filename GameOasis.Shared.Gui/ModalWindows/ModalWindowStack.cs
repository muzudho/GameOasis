namespace GameOasis.Shared.Gui.ModalWindows;

/// <summary>Tracks the foreground modal by an identifier supplied by its owner.</summary>
public sealed class ModalWindowStack
{
    private readonly List<string> _items = [];

    public string? Current => _items.Count == 0 ? null : _items[^1];

    public void Activate(string windowId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);
        _items.Remove(windowId);
        _items.Add(windowId);
    }

    public void Deactivate(string windowId) => _items.Remove(windowId);
}
