using static MonitorTray.Native;

namespace MonitorTray.Tests;

[TestClass]
public class SavedMonitorStoreTests
{
    [TestMethod]
    public void RoundTripKeepsEveryField()
    {
        var saved = TestData.Saved(
            TestData.SourceMode(id: 2, width: 3840, height: 2160, x: -3840, y: 120),
            TestData.TargetMode(id: 200),
            refX: 10, refY: -20);
        var original = new Dictionary<string, SavedMonitor> { [@"\\?\DISPLAY#ABC#1"] = saved };

        var lines = SavedMonitorStore.Serialize(original);
        var loaded = SavedMonitorStore.Parse(lines);

        var back = loaded[@"\\?\DISPLAY#ABC#1"];
        Assert.AreEqual(saved.Path.SourceInfo.Id, back.Path.SourceInfo.Id);
        Assert.AreEqual(saved.Path.TargetInfo.Id, back.Path.TargetInfo.Id);
        Assert.AreEqual(saved.Path.TargetInfo.RefreshRate.Numerator, back.Path.TargetInfo.RefreshRate.Numerator);
        Assert.AreEqual(3840u, back.Source!.Value.SourceWidth);
        Assert.AreEqual(2160u, back.Source.Value.SourceHeight);
        Assert.AreEqual(-3840, back.Source.Value.SourceX);
        Assert.AreEqual(120, back.Source.Value.SourceY);
        Assert.AreEqual(200u, back.Target!.Value.Id);
        Assert.AreEqual(7u, back.RefAdapter.LowPart);
        Assert.AreEqual(-3, back.RefAdapter.HighPart);
        Assert.AreEqual(10, back.RefX);
        Assert.AreEqual(-20, back.RefY);
        Assert.IsTrue(back.HasRef);
    }

    [TestMethod]
    public void RoundTripKeepsMissingModesAndReference()
    {
        var original = new Dictionary<string, SavedMonitor> { ["a"] = TestData.Saved(hasRef: false) };

        var back = SavedMonitorStore.Parse(SavedMonitorStore.Serialize(original))["a"];

        Assert.IsNull(back.Source);
        Assert.IsNull(back.Target);
        Assert.IsFalse(back.HasRef);
    }

    [TestMethod]
    public void ParseSkipsShortLinesAndThrowsOnCorruptData()
    {
        Assert.AreEqual(0, SavedMonitorStore.Parse(["not\tenough\tfields"]).Count);

        var corrupt = "key\t!!!\t\t\t1\t0\t0\t0\t0\t0";
        Assert.ThrowsExactly<FormatException>(() => SavedMonitorStore.Parse([corrupt]));
    }

    [TestMethod]
    public void RebindTargetsTheCandidateWithTheSameSource()
    {
        var saved = TestData.Saved(TestData.SourceMode(id: 2), TestData.TargetMode(id: 200));
        var candidates = new[]
        {
            TestData.Path(adapterLow: 50, sourceId: 0, targetId: 900),
            TestData.Path(adapterLow: 60, adapterHigh: 4, sourceId: 2, targetId: 901),
        };

        var rebound = SavedMonitorStore.Rebind(saved, candidates);

        Assert.AreEqual(60u, rebound.Path.TargetInfo.AdapterId.LowPart);
        Assert.AreEqual(4, rebound.Path.SourceInfo.AdapterId.HighPart);
        Assert.AreEqual(901u, rebound.Path.TargetInfo.Id);
        Assert.AreEqual(60u, rebound.Source!.Value.AdapterId.LowPart);
        Assert.AreEqual(2u, rebound.Source.Value.Id);
        Assert.AreEqual(60u, rebound.Target!.Value.AdapterId.LowPart);
        Assert.AreEqual(901u, rebound.Target.Value.Id);
    }

    [TestMethod]
    public void RebindFallsBackToFirstCandidateWhenNoSourceMatches()
    {
        var saved = TestData.Saved(TestData.SourceMode(id: 2));
        var candidates = new[] { TestData.Path(adapterLow: 50, sourceId: 5, targetId: 900) };

        var rebound = SavedMonitorStore.Rebind(saved, candidates);

        Assert.AreEqual(900u, rebound.Path.TargetInfo.Id);
        Assert.AreEqual(5u, rebound.Path.SourceInfo.Id);
    }

    [TestMethod]
    public void ShiftMovesSavedPositionWithTheReferenceMonitor()
    {
        var saved = TestData.Saved(hasRef: true, refX: 0, refY: 0);
        var source = TestData.SourceMode(x: -1920, y: 0);

        var shifted = SavedMonitorStore.ShiftToReference(source, saved, TestData.SourceMode(x: 100, y: -40));

        Assert.AreEqual(-1820, shifted.SourceX);
        Assert.AreEqual(-40, shifted.SourceY);
    }

    [TestMethod]
    public void ShiftLeavesPositionAloneWithoutAReference()
    {
        var source = TestData.SourceMode(x: -1920, y: 15);

        var noRefSaved = SavedMonitorStore.ShiftToReference(source, TestData.Saved(hasRef: false), TestData.SourceMode(x: 500));
        var noCurrent = SavedMonitorStore.ShiftToReference(source, TestData.Saved(hasRef: true), null);

        Assert.AreEqual(-1920, noRefSaved.SourceX);
        Assert.AreEqual(-1920, noCurrent.SourceX);
        Assert.AreEqual(15, noCurrent.SourceY);
    }
}
