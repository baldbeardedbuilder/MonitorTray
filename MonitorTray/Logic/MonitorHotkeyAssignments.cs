namespace MonitorTray;

internal sealed class MonitorHotkeyAssignments
{
    private readonly (int Id, MonitorIdentity Monitor)?[] _hotkeys = new (int, MonitorIdentity)?[MonitorHotkeys.Maximum];
    private int _nextId = 1;

    public void Update(IReadOnlyList<MonitorIdentity?> monitors, Func<int, int, bool> register, Action<int> unregister)
    {
        var count = MonitorHotkeys.Count(monitors.Count);
        for (var index = 0; index < _hotkeys.Length; index++)
        {
            if (_hotkeys[index] is { } registered &&
                (index >= count || registered.Monitor != monitors[index]))
            {
                unregister(registered.Id);
                _hotkeys[index] = null;
            }
        }

        for (var index = 0; index < count; index++)
        {
            if (_hotkeys[index] is not null || monitors[index] is not { } monitor) continue;
            var id = NextId();
            if (register(id, index + 1))
                _hotkeys[index] = (id, monitor);
        }
    }

    public int? ShortcutFor(MonitorIdentity monitor)
    {
        for (var index = 0; index < _hotkeys.Length; index++)
            if (_hotkeys[index] is { } registered && registered.Monitor == monitor)
                return index + 1;
        return null;
    }

    public MonitorIdentity? MonitorFor(int id)
    {
        foreach (var hotkey in _hotkeys)
            if (hotkey is { } registered && registered.Id == id)
                return registered.Monitor;
        return null;
    }

    public void Clear(Action<int> unregister)
    {
        foreach (var hotkey in _hotkeys)
            if (hotkey is { } registered)
                unregister(registered.Id);
        Array.Clear(_hotkeys);
    }

    private int NextId()
    {
        int id;
        do
        {
            id = _nextId++;
            if (_nextId > 0xBFFF) _nextId = 1;
        } while (_hotkeys.Any(h => h is { } registered && registered.Id == id));
        return id;
    }
}
