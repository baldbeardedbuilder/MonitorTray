using static MonitorTray.Native;

namespace MonitorTray.Tests;

internal static class TestData
{
    public static PathInfo Path(uint adapterLow = 1, int adapterHigh = 0, uint sourceId = 0, uint targetId = 100,
        uint tech = 5, uint flags = PATH_ACTIVE)
    {
        var p = new PathInfo { Flags = flags };
        p.SourceInfo.AdapterId = new Luid { LowPart = adapterLow, HighPart = adapterHigh };
        p.SourceInfo.Id = sourceId;
        p.SourceInfo.ModeInfoIdx = 0;
        p.TargetInfo.AdapterId = new Luid { LowPart = adapterLow, HighPart = adapterHigh };
        p.TargetInfo.Id = targetId;
        p.TargetInfo.ModeInfoIdx = 1;
        p.TargetInfo.OutputTechnology = tech;
        p.TargetInfo.RefreshRate = new Rational { Numerator = 144000, Denominator = 1000 };
        p.TargetInfo.TargetAvailable = 1;
        return p;
    }

    public static ModeInfo SourceMode(uint adapterLow = 1, uint id = 0, uint width = 2560, uint height = 1440, int x = 0, int y = 0) =>
        new()
        {
            InfoType = MODE_INFO_SOURCE,
            Id = id,
            AdapterId = new Luid { LowPart = adapterLow },
            SourceWidth = width,
            SourceHeight = height,
            SourceX = x,
            SourceY = y,
        };

    public static ModeInfo TargetMode(uint adapterLow = 1, uint id = 100) =>
        new() { InfoType = 2, Id = id, AdapterId = new Luid { LowPart = adapterLow } };

    public static SavedMonitor Saved(ModeInfo? source = null, ModeInfo? target = null, bool hasRef = true,
        int refX = 0, int refY = 0) =>
        new(Path(sourceId: 2, targetId: 200), source, target,
            new Luid { LowPart = 7, HighPart = -3 }, 1, refX, refY, hasRef);
}
