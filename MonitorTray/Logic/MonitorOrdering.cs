using static MonitorTray.Native;

namespace MonitorTray;

internal static class MonitorOrdering
{
    public static IEnumerable<PathInfo> ByTarget(IEnumerable<PathInfo> paths) =>
        paths.OrderBy(p => p.TargetInfo.AdapterId.HighPart)
            .ThenBy(p => p.TargetInfo.AdapterId.LowPart)
            .ThenBy(p => p.TargetInfo.Id);
}
