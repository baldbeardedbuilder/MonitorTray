namespace MonitorTray;

/// <summary>Global shortcuts (Ctrl+Alt+Shift+1..9) that toggle monitors by their position in the flyout.</summary>
internal static class MonitorHotkeys
{
    public const int Count = 9;
    public const uint Modifiers = Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_SHIFT | Native.MOD_NOREPEAT;

    public static uint VirtualKey(int index) => (uint)('1' + index);

    public static string Label(int index) => $"Ctrl+Alt+Shift+{index + 1}";

    /// <summary>
    /// Decides what pressing the shortcut for <paramref name="index"/> should do, given each monitor's active state.
    /// Returns the new enabled state, or null when there's no such monitor or it's the last active one.
    /// </summary>
    public static bool? Toggle(IReadOnlyList<bool> active, int index)
    {
        if (index < 0 || index >= active.Count)
            return null;
        if (active[index] && active.Count(a => a) <= 1)
            return null;
        return !active[index];
    }
}
