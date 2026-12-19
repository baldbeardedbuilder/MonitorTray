using static MonitorTray.Native;

namespace MonitorTray;

public enum DisplayTopology { PcScreenOnly, Duplicate, Extend, SecondScreenOnly }

internal static class TopologyDetector
{
    public static bool IsInternal(uint tech) =>
        tech == OUTPUT_TECH_INTERNAL || tech == OUTPUT_TECH_DISPLAYPORT_EMBEDDED || tech == OUTPUT_TECH_UDI_EMBEDDED;

    public static bool SameSource(in PathSourceInfo a, in PathSourceInfo b) =>
        a.AdapterId.LowPart == b.AdapterId.LowPart && a.AdapterId.HighPart == b.AdapterId.HighPart && a.Id == b.Id;

    public static DisplayTopology Detect(IReadOnlyList<PathInfo> active)
    {
        if (active.Count <= 1)
            return active.Count == 1 && !IsInternal(active[0].TargetInfo.OutputTechnology)
                ? DisplayTopology.SecondScreenOnly
                : DisplayTopology.PcScreenOnly;

        for (var i = 0; i < active.Count; i++)
            for (var j = i + 1; j < active.Count; j++)
                if (SameSource(active[i].SourceInfo, active[j].SourceInfo))
                    return DisplayTopology.Duplicate;

        return DisplayTopology.Extend;
    }
}
