namespace MonitorTray;

internal readonly record struct MonitorIdentity(uint AdapterLow, int AdapterHigh, uint TargetId, string DevicePath);

internal static class MonitorHotkeys
{
    public const int Maximum = 9;

    public static int Count(int monitorCount) =>
        Math.Clamp(monitorCount, 0, Maximum);

    public static int? MonitorIndex(int hotkeyId)
    {
        if (hotkeyId < 1 || hotkeyId > Maximum)
            return null;
        return hotkeyId - 1;
    }

    public static int HotkeyId(int monitorIndex) =>
        monitorIndex >= 0 && monitorIndex < Maximum ? monitorIndex + 1 : 0;

    public static MonitorIdentity?[] EligibleMonitors(IReadOnlyList<(MonitorIdentity Identity, bool IsActive)> monitors)
    {
        var activeCount = monitors.Count(m => m.IsActive);
        return monitors.Select(m => m.IsActive && activeCount <= 1 ? (MonitorIdentity?)null : m.Identity).ToArray();
    }
}
