namespace MonitorTray.Tests;

[TestClass]
public class MonitorOrderingTests
{
    [TestMethod]
    public void OrderIsIndependentOfPathPriorityAndActiveState()
    {
        var first = TestData.Path(adapterLow: 1, targetId: 100);
        var second = TestData.Path(adapterLow: 1, targetId: 101);
        var before = MonitorOrdering.ByTarget([first, second]).Select(p => p.TargetInfo.Id).ToArray();

        first.Flags = 0;
        var after = MonitorOrdering.ByTarget([second, first]).Select(p => p.TargetInfo.Id).ToArray();

        CollectionAssert.AreEqual(new uint[] { 100, 101 }, before);
        CollectionAssert.AreEqual(before, after);
    }

    [TestMethod]
    public void OrdersByAdapterAndTargetIdentity()
    {
        var paths = new[]
        {
            TestData.Path(adapterLow: 1, adapterHigh: 1, targetId: 0),
            TestData.Path(adapterLow: 2, adapterHigh: 0, targetId: 0),
            TestData.Path(adapterLow: 1, adapterHigh: 0, targetId: 101),
            TestData.Path(adapterLow: 1, adapterHigh: 0, targetId: 100),
        };

        var ordered = MonitorOrdering.ByTarget(paths)
            .Select(p => (p.TargetInfo.AdapterId.HighPart, p.TargetInfo.AdapterId.LowPart, p.TargetInfo.Id))
            .ToArray();

        CollectionAssert.AreEqual(new[] { (0, 1u, 100u), (0, 1u, 101u), (0, 2u, 0u), (1, 1u, 0u) }, ordered);
    }
}
