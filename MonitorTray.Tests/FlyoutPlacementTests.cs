namespace MonitorTray.Tests;

[TestClass]
public class FlyoutPlacementTests
{
    // 1920x1080 work area at the origin, 360x300 flyout, 12px margin.
    private static (int X, int Y) Place(int cursorX, int cursorY, int workX = 0, int workY = 0) =>
        FlyoutPlacement.Compute(cursorX, cursorY, 360, 300, workX, workY, 1920, 1040, 12);

    [TestMethod]
    public void CentersOnTheTrayClickAndOpensAboveALowerHalfTaskbar()
    {
        var (x, y) = Place(1000, 1060);

        Assert.AreEqual(820, x);
        Assert.AreEqual(1040 - 300 - 12, y);
    }

    [TestMethod]
    public void KeepsTheFlyoutInsideTheRightEdge()
    {
        var (x, _) = Place(1915, 1060);

        Assert.AreEqual(1920 - 360 - 12, x);
    }

    [TestMethod]
    public void KeepsTheFlyoutInsideTheLeftEdge()
    {
        var (x, _) = Place(5, 1060);

        Assert.AreEqual(12, x);
    }

    [TestMethod]
    public void OpensBelowATopTaskbar()
    {
        var (_, y) = Place(1000, 10, workY: 48);

        Assert.AreEqual(48 + 12, y);
    }

    [TestMethod]
    public void RespectsAWorkAreaThatDoesNotStartAtTheOrigin()
    {
        var (x, y) = Place(-1000, 1060, workX: -1920);

        Assert.AreEqual(-1180, x);
        Assert.AreEqual(1040 - 300 - 12, y);
    }

    [TestMethod]
    public void DoesNotThrowWhenTheWorkAreaIsSmallerThanTheFlyout()
    {
        var (x, _) = FlyoutPlacement.Compute(100, 100, 360, 300, 0, 0, 200, 200, 12);

        Assert.AreEqual(12, x);
    }
}
