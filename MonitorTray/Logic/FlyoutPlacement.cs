namespace MonitorTray;

internal static class FlyoutPlacement
{
    // Centers the flyout on the tray click, keeps it inside the work area, and opens
    // toward the bottom when the click was in the lower half of the screen.
    public static (int X, int Y) Compute(
        int cursorX, int cursorY, int width, int height,
        int workX, int workY, int workWidth, int workHeight, int margin)
    {
        var minX = workX + margin;
        var maxX = Math.Max(minX, workX + workWidth - width - margin);
        var x = Math.Clamp(cursorX - width / 2, minX, maxX);
        var y = cursorY > workY + workHeight / 2
            ? workY + workHeight - height - margin
            : workY + margin;
        return (x, y);
    }
}
