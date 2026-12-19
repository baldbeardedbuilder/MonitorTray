using System.Runtime.InteropServices;
using static MonitorTray.Native;

namespace MonitorTray;

// What a monitor looked like when we disabled it, so it can come back exactly as it was.
internal sealed record SavedMonitor(
    PathInfo Path, ModeInfo? Source, ModeInfo? Target,
    Luid RefAdapter, uint RefSourceId, int RefX, int RefY, bool HasRef);

internal static class SavedMonitorStore
{
    public static string[] Serialize(IReadOnlyDictionary<string, SavedMonitor> saved) =>
        saved.Select(kv =>
        {
            var s = kv.Value;
            return string.Join('\t', kv.Key, Pack(s.Path),
                s.Source is { } src ? Pack(src) : "", s.Target is { } tgt ? Pack(tgt) : "",
                s.RefAdapter.LowPart, s.RefAdapter.HighPart, s.RefSourceId, s.RefX, s.RefY, s.HasRef ? 1 : 0);
        }).ToArray();

    // Malformed lines are skipped; a line that can't be decoded throws so the caller can discard the file.
    public static Dictionary<string, SavedMonitor> Parse(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, SavedMonitor>();
        foreach (var line in lines)
        {
            var f = line.Split('\t');
            if (f.Length < 10) continue;
            result[f[0]] = new SavedMonitor(
                Unpack<PathInfo>(f[1]),
                f[2].Length > 0 ? Unpack<ModeInfo>(f[2]) : null,
                f[3].Length > 0 ? Unpack<ModeInfo>(f[3]) : null,
                new Luid { LowPart = uint.Parse(f[4]), HighPart = int.Parse(f[5]) },
                uint.Parse(f[6]), int.Parse(f[7]), int.Parse(f[8]), f[9] == "1");
        }
        return result;
    }

    // Adapter LUIDs and target ids change across reboots; retarget the saved state at the current ones.
    public static SavedMonitor Rebind(SavedMonitor stored, IReadOnlyList<PathInfo> candidates)
    {
        var idx = -1;
        for (var i = 0; i < candidates.Count && idx < 0; i++)
            if (candidates[i].SourceInfo.Id == stored.Path.SourceInfo.Id)
                idx = i;
        var cand = candidates[idx >= 0 ? idx : 0];

        var path = stored.Path;
        path.TargetInfo.AdapterId = cand.TargetInfo.AdapterId;
        path.TargetInfo.Id = cand.TargetInfo.Id;
        path.SourceInfo.AdapterId = cand.SourceInfo.AdapterId;
        path.SourceInfo.Id = cand.SourceInfo.Id;

        var source = stored.Source;
        if (source is { } s)
        {
            s.AdapterId = cand.SourceInfo.AdapterId;
            s.Id = cand.SourceInfo.Id;
            source = s;
        }
        var target = stored.Target;
        if (target is { } t)
        {
            t.AdapterId = cand.TargetInfo.AdapterId;
            t.Id = cand.TargetInfo.Id;
            target = t;
        }
        return stored with { Path = path, Source = source, Target = target };
    }

    // Windows may have shifted the remaining monitors since we saved; move the saved position by the same amount.
    public static ModeInfo ShiftToReference(ModeInfo source, SavedMonitor saved, ModeInfo? currentReference)
    {
        if (saved.HasRef && currentReference is { } cur)
        {
            source.SourceX += cur.SourceX - saved.RefX;
            source.SourceY += cur.SourceY - saved.RefY;
        }
        return source;
    }

    private static string Pack<T>(T value) where T : unmanaged =>
        Convert.ToBase64String(MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref value, 1)));

    private static T Unpack<T>(string text) where T : unmanaged => MemoryMarshal.Read<T>(Convert.FromBase64String(text));
}
