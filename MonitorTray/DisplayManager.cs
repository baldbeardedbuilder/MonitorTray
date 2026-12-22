using System.Runtime.InteropServices;
using static MonitorTray.Native;

namespace MonitorTray;

public sealed record MonitorInfo(
    string Name,
    string Detail,
    bool IsActive,
    bool IsPrimary,
    bool IsInternal,
    uint AdapterLow,
    int AdapterHigh,
    uint TargetId,
    string DevicePath)
{
    internal MonitorIdentity Identity => new(AdapterLow, AdapterHigh, TargetId, DevicePath);
}

internal sealed record DisplaySnapshot(List<MonitorInfo> Monitors, DisplayTopology Topology);

internal static class DisplayManager
{
    private static (PathInfo[] Paths, ModeInfo[] Modes)? Query(uint flags)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (GetDisplayConfigBufferSizes(flags, out var np, out var nm) != 0)
                break;
            var paths = new PathInfo[np];
            var modes = new ModeInfo[nm];
            var rc = QueryDisplayConfig(flags, ref np, paths, ref nm, modes, IntPtr.Zero);
            if (rc == 0)
            {
                Array.Resize(ref paths, (int)np);
                Array.Resize(ref modes, (int)nm);
                return (paths, modes);
            }
            if (rc != 122) // ERROR_INSUFFICIENT_BUFFER: retry
                break;
        }
        return null;
    }

    private static bool SameTarget(in PathInfo p, uint low, int high, uint id) =>
        p.TargetInfo.AdapterId.LowPart == low && p.TargetInfo.AdapterId.HighPart == high && p.TargetInfo.Id == id;

    private static (string Name, string DevicePath) TargetName(in PathTargetInfo target)
    {
        var req = new TargetDeviceName
        {
            Type = 2, // DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME
            Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<TargetDeviceName>(),
            AdapterId = target.AdapterId,
            Id = target.Id,
            MonitorFriendlyDeviceName = "",
            MonitorDevicePath = "",
        };
        return DisplayConfigGetDeviceInfo(ref req) == 0
            ? (req.MonitorFriendlyDeviceName.Trim(), req.MonitorDevicePath)
            : ("", "");
    }

    public static DisplaySnapshot? GetSnapshot()
    {
        if (Query(QDC_ALL_PATHS) is not { } allResult ||
            Query(QDC_ONLY_ACTIVE_PATHS) is not { } activeResult)
            return null;
        var (all, _) = allResult;
        var (active, activeModes) = activeResult;
        var result = new List<MonitorInfo>();
        var seen = new HashSet<(uint, int, uint)>();
        var unnamed = 0;

        foreach (var path in MonitorOrdering.ByTarget(all))
        {
            var t = path.TargetInfo;
            if (t.TargetAvailable == 0 || !seen.Add((t.AdapterId.LowPart, t.AdapterId.HighPart, t.Id)))
                continue;

            var internalPanel = TopologyDetector.IsInternal(t.OutputTechnology);
            var (friendly, devicePath) = TargetName(t);
            var name = friendly;
            if (internalPanel && (name.Length == 0 || name.StartsWith("Generic", StringComparison.OrdinalIgnoreCase)))
                name = "Built-in display";
            else if (name.Length == 0)
                name = $"Display {++unnamed}";

            var activePath = active.FirstOrDefault(p => SameTarget(p, t.AdapterId.LowPart, t.AdapterId.HighPart, t.Id));
            var isActive = active.Any(p => SameTarget(p, t.AdapterId.LowPart, t.AdapterId.HighPart, t.Id));

            var detail = "Disabled";
            var primary = false;
            if (isActive)
            {
                detail = "Enabled";
                var idx = activePath.SourceInfo.ModeInfoIdx;
                if (idx != MODE_IDX_INVALID && idx < activeModes.Length && activeModes[idx].InfoType == MODE_INFO_SOURCE)
                {
                    var m = activeModes[idx];
                    detail = $"{m.SourceWidth} × {m.SourceHeight}";
                    var rr = activePath.TargetInfo.RefreshRate;
                    if (rr.Denominator != 0)
                        detail += $" @ {Math.Round((double)rr.Numerator / rr.Denominator)} Hz";
                    primary = m.SourceX == 0 && m.SourceY == 0;
                }
                if (primary) detail += " · Primary";
            }

            result.Add(new MonitorInfo(name, detail, isActive, primary, internalPanel,
                t.AdapterId.LowPart, t.AdapterId.HighPart, t.Id, devicePath));
        }

        return new DisplaySnapshot(result, TopologyDetector.Detect(active));
    }

    public static bool SetTopology(DisplayTopology topology)
    {
        var flag = topology switch
        {
            DisplayTopology.PcScreenOnly => SDC_TOPOLOGY_INTERNAL,
            DisplayTopology.Duplicate => SDC_TOPOLOGY_CLONE,
            DisplayTopology.Extend => SDC_TOPOLOGY_EXTEND,
            _ => SDC_TOPOLOGY_EXTERNAL,
        };
        return SetDisplayConfig(0, null, 0, null, SDC_APPLY | flag) == 0;
    }

    private static readonly Dictionary<string, SavedMonitor> Saved = new();

    private static readonly string StorePath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorTray", "monitors.txt");

    static DisplayManager() => LoadSaved();

    private static void SaveSaved()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(StorePath)!);
            File.WriteAllLines(StorePath, SavedMonitorStore.Serialize(Saved));
        }
        catch (Exception ex)
        {
            App.Log($"Could not save monitor settings: {ex.Message}");
        }
    }

    private static void LoadSaved()
    {
        try
        {
            if (!File.Exists(StorePath)) return;
            foreach (var (key, value) in SavedMonitorStore.Parse(File.ReadAllLines(StorePath)))
                Saved[key] = value;
        }
        catch (Exception ex)
        {
            App.Log($"Could not load monitor settings: {ex.Message}");
            Saved.Clear();
        }
    }

    public static bool SetMonitorEnabled(MonitorInfo monitor, bool enable, bool allowTopologyFallback = true)
    {
        var key = (monitor.AdapterLow, monitor.AdapterHigh, monitor.TargetId);
        var saveKey = string.IsNullOrEmpty(monitor.DevicePath)
            ? $"{key.AdapterLow}:{key.AdapterHigh}:{key.TargetId}" : monitor.DevicePath;
        if (Query(QDC_ONLY_ACTIVE_PATHS) is not { } activeResult)
            return false;
        var (active, modes) = activeResult;
        var paths = new List<PathInfo>();
        var newModes = new List<ModeInfo>();
        var remap = new Dictionary<uint, uint>();

        uint Remap(uint idx)
        {
            if (idx == MODE_IDX_INVALID || idx >= modes.Length) return MODE_IDX_INVALID;
            if (!remap.TryGetValue(idx, out var mapped))
            {
                mapped = (uint)newModes.Count;
                newModes.Add(modes[idx]);
                remap[idx] = mapped;
            }
            return mapped;
        }

        ModeInfo? ModeAt(uint idx) => idx != MODE_IDX_INVALID && idx < modes.Length ? modes[idx] : null;

        PathInfo? removed = null;
        foreach (var p in active)
        {
            if (!enable && removed is null && SameTarget(p, key.Item1, key.Item2, key.Item3))
            {
                removed = p;
                continue;
            }
            if (!enable && SameTarget(p, key.Item1, key.Item2, key.Item3))
                continue;
            var copy = p;
            copy.SourceInfo.ModeInfoIdx = Remap(p.SourceInfo.ModeInfoIdx);
            copy.TargetInfo.ModeInfoIdx = Remap(p.TargetInfo.ModeInfoIdx);
            paths.Add(copy);
        }

        if (!enable)
        {
            if (paths.Count == 0 || removed is not { } gone)
                return false; // never disable the last remaining display

            var reference = active.Select(p => (Path: p, Mode: ModeAt(p.SourceInfo.ModeInfoIdx)))
                .FirstOrDefault(x => !SameTarget(x.Path, key.Item1, key.Item2, key.Item3) && x.Mode is { InfoType: MODE_INFO_SOURCE });
            Saved[saveKey] = new SavedMonitor(gone, ModeAt(gone.SourceInfo.ModeInfoIdx), ModeAt(gone.TargetInfo.ModeInfoIdx),
                reference.Path.SourceInfo.AdapterId, reference.Path.SourceInfo.Id,
                reference.Mode?.SourceX ?? 0, reference.Mode?.SourceY ?? 0, reference.Mode is not null);
            SaveSaved();
            return Apply(paths, newModes);
        }

        if (Query(QDC_ALL_PATHS) is not { } allResult)
            return false;
        var (all, _) = allResult;
        var candidates = all.Where(p => p.TargetInfo.TargetAvailable != 0 && SameTarget(p, key.Item1, key.Item2, key.Item3)).ToList();
        if (candidates.Count == 0) return false;

        // Attempt 1: restore the exact path and modes saved when it was disabled.
        if (Saved.TryGetValue(saveKey, out var stored)
            && SavedMonitorStore.Rebind(stored, candidates) is { Source: { } rawSource } saved
            && !paths.Any(p => TopologyDetector.SameSource(p.SourceInfo, saved.Path.SourceInfo)))
        {
            var exactPaths = new List<PathInfo>(paths);
            var exactModes = new List<ModeInfo>(newModes);

            var now = active.Select(p => ModeAt(p.SourceInfo.ModeInfoIdx))
                .Zip(active, (m, p) => (m, p))
                .FirstOrDefault(x => x.m is { InfoType: MODE_INFO_SOURCE } && x.p.SourceInfo.Id == saved.RefSourceId
                    && x.p.SourceInfo.AdapterId.LowPart == saved.RefAdapter.LowPart
                    && x.p.SourceInfo.AdapterId.HighPart == saved.RefAdapter.HighPart);
            var source = SavedMonitorStore.ShiftToReference(rawSource, saved, now.m);

            var chosen = saved.Path;
            chosen.Flags |= PATH_ACTIVE;
            chosen.SourceInfo.ModeInfoIdx = (uint)exactModes.Count;
            exactModes.Add(source);
            if (saved.Target is { } target)
            {
                chosen.TargetInfo.ModeInfoIdx = (uint)exactModes.Count;
                exactModes.Add(target);
            }
            else
            {
                chosen.TargetInfo.ModeInfoIdx = MODE_IDX_INVALID;
            }
            exactPaths.Add(chosen);
            if (Apply(exactPaths, exactModes))
            {
                Saved.Remove(saveKey);
                SaveSaved();
                return true;
            }
        }

        // Attempt 2: no saved state, let Windows choose modes (prefer an unused source so it extends).
        var freeIdx = candidates.FindIndex(c => !paths.Any(p => TopologyDetector.SameSource(p.SourceInfo, c.SourceInfo)));
        var auto = candidates[freeIdx >= 0 ? freeIdx : 0];
        auto.Flags |= PATH_ACTIVE;
        auto.SourceInfo.ModeInfoIdx = MODE_IDX_INVALID;
        auto.TargetInfo.ModeInfoIdx = MODE_IDX_INVALID;
        var autoPaths = new List<PathInfo>(paths) { auto };
        return Apply(autoPaths, newModes) || (allowTopologyFallback && SetTopology(DisplayTopology.Extend));
    }

    private static bool Apply(List<PathInfo> paths, List<ModeInfo> modes)
    {
        var flags = SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_SAVE_TO_DATABASE | SDC_ALLOW_CHANGES;
        return SetDisplayConfig((uint)paths.Count, paths.ToArray(), (uint)modes.Count, modes.ToArray(), flags) == 0;
    }
}

