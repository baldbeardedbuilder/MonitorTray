using static MonitorTray.Native;

namespace MonitorTray.Tests;

[TestClass]
public class TopologyDetectorTests
{
    [TestMethod]
    public void NoActiveDisplaysMeansPcScreenOnly() =>
        Assert.AreEqual(DisplayTopology.PcScreenOnly, TopologyDetector.Detect([]));

    [TestMethod]
    public void OneInternalDisplayIsPcScreenOnly() =>
        Assert.AreEqual(DisplayTopology.PcScreenOnly,
            TopologyDetector.Detect([TestData.Path(tech: OUTPUT_TECH_INTERNAL)]));

    [TestMethod]
    public void OneExternalDisplayIsSecondScreenOnly() =>
        Assert.AreEqual(DisplayTopology.SecondScreenOnly,
            TopologyDetector.Detect([TestData.Path(tech: 5)]));

    [TestMethod]
    public void DisplaysWithSeparateSourcesAreExtended() =>
        Assert.AreEqual(DisplayTopology.Extend,
            TopologyDetector.Detect([TestData.Path(sourceId: 0, targetId: 100), TestData.Path(sourceId: 1, targetId: 101)]));

    [TestMethod]
    public void DisplaysSharingASourceAreDuplicated() =>
        Assert.AreEqual(DisplayTopology.Duplicate,
            TopologyDetector.Detect([TestData.Path(sourceId: 0, targetId: 100), TestData.Path(sourceId: 0, targetId: 101)]));

    [TestMethod]
    public void SameSourceIdOnDifferentAdaptersIsNotDuplicate() =>
        Assert.AreEqual(DisplayTopology.Extend,
            TopologyDetector.Detect([TestData.Path(adapterLow: 1, sourceId: 0), TestData.Path(adapterLow: 2, sourceId: 0)]));

    [TestMethod]
    [DataRow(OUTPUT_TECH_INTERNAL, true)]
    [DataRow(OUTPUT_TECH_DISPLAYPORT_EMBEDDED, true)]
    [DataRow(OUTPUT_TECH_UDI_EMBEDDED, true)]
    [DataRow(5u, false)]
    public void IsInternalRecognizesBuiltInPanels(uint tech, bool expected) =>
        Assert.AreEqual(expected, TopologyDetector.IsInternal(tech));
}
