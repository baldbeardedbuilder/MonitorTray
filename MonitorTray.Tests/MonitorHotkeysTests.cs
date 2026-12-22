namespace MonitorTray.Tests;

[TestClass]
public class MonitorHotkeysTests
{
    [TestMethod]
    public void TogglesTheMonitorAtTheGivenPosition()
    {
        bool[] active = [true, true, false];

        Assert.IsFalse(MonitorHotkeys.Toggle(active, 0));
        Assert.IsTrue(MonitorHotkeys.Toggle(active, 2));
    }

    [TestMethod]
    public void NeverDisablesTheLastActiveMonitor()
    {
        bool[] active = [false, true];

        Assert.IsNull(MonitorHotkeys.Toggle(active, 1));
        Assert.IsTrue(MonitorHotkeys.Toggle(active, 0));
    }

    [TestMethod]
    public void IgnoresShortcutsWithNoMatchingMonitor()
    {
        bool[] active = [true, true];

        Assert.IsNull(MonitorHotkeys.Toggle(active, 2));
        Assert.IsNull(MonitorHotkeys.Toggle(active, -1));
    }
}
