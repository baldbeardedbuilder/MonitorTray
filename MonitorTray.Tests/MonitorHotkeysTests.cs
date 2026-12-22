namespace MonitorTray.Tests;

[TestClass]
public class MonitorHotkeysTests
{
    [TestMethod]
    public void CountsAtMostNineMonitors()
    {
        Assert.AreEqual(0, MonitorHotkeys.Count(0));
        Assert.AreEqual(9, MonitorHotkeys.Count(9));
        Assert.AreEqual(9, MonitorHotkeys.Count(12));
    }

    [TestMethod]
    public void MapsHotkeysOneThroughNine()
    {
        for (var index = 0; index < MonitorHotkeys.Maximum; index++)
        {
            var id = MonitorHotkeys.HotkeyId(index);
            Assert.AreEqual(index + 1, id);
            Assert.AreEqual(index, MonitorHotkeys.MonitorIndex(id));
        }

        Assert.IsNull(MonitorHotkeys.MonitorIndex(0));
        Assert.IsNull(MonitorHotkeys.MonitorIndex(10));
        Assert.AreEqual(0, MonitorHotkeys.HotkeyId(-1));
        Assert.AreEqual(0, MonitorHotkeys.HotkeyId(9));
    }
}
