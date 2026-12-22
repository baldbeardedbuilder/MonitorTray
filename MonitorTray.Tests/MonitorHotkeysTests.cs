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

    [TestMethod]
    public void ShowsOnlyRegisteredShortcutsAndRetriesFailures()
    {
        var first = new MonitorIdentity(1, 0, 1, "first");
        var second = new MonitorIdentity(1, 0, 2, "second");
        var assignments = new MonitorHotkeyAssignments();
        var ids = new Dictionary<int, int>();
        assignments.Update([first, second], (id, digit) =>
        {
            ids[digit] = id;
            return digit != 2;
        }, _ => { });

        Assert.AreEqual(1, assignments.ShortcutFor(first));
        Assert.IsNull(assignments.ShortcutFor(second));
        Assert.IsNull(assignments.MonitorFor(ids[2]));

        assignments.Update([first, second], (id, digit) =>
        {
            ids[digit] = id;
            return true;
        }, _ => Assert.Fail("Unchanged registrations should be retained"));
        Assert.AreEqual(2, assignments.ShortcutFor(second));
        Assert.AreEqual(second, assignments.MonitorFor(ids[2]));
    }

    [TestMethod]
    public void ReassignmentDoesNotResolveOldHotkeyMessagesToAnotherMonitor()
    {
        var first = new MonitorIdentity(1, 0, 1, "first");
        var second = new MonitorIdentity(1, 0, 2, "second");
        var assignments = new MonitorHotkeyAssignments();
        var ids = new Dictionary<int, int>();
        var removed = new List<int>();
        bool Register(int id, int digit) { ids[digit] = id; return true; }
        assignments.Update([first, second], Register, removed.Add);
        var oldFirstId = ids[1];
        var oldSecondId = ids[2];

        assignments.Update([second], Register, removed.Add);

        CollectionAssert.AreEquivalent(new[] { oldFirstId, oldSecondId }, removed);
        Assert.IsNull(assignments.MonitorFor(oldFirstId));
        Assert.IsNull(assignments.MonitorFor(oldSecondId));
        Assert.AreEqual(second, assignments.MonitorFor(ids[1]));
        Assert.AreEqual(1, assignments.ShortcutFor(second));
        Assert.IsNull(assignments.ShortcutFor(first));
    }

    [TestMethod]
    public void IneligibleMonitorLeavesItsDigitFreeWithoutRenumbering()
    {
        var first = new MonitorIdentity(1, 0, 1, "first");
        var second = new MonitorIdentity(1, 0, 2, "second");
        var assignments = new MonitorHotkeyAssignments();
        var ids = new Dictionary<int, int>();
        var removed = new List<int>();
        bool Register(int id, int digit) { ids[digit] = id; return true; }

        assignments.Update([first, second], Register, removed.Add);
        var oldFirstId = ids[1];
        var secondId = ids[2];
        assignments.Update([null, second], Register, removed.Add);

        CollectionAssert.AreEqual(new[] { oldFirstId }, removed);
        Assert.IsNull(assignments.ShortcutFor(first));
        Assert.IsNull(assignments.MonitorFor(oldFirstId));
        Assert.AreEqual(2, assignments.ShortcutFor(second));
        Assert.AreEqual(second, assignments.MonitorFor(secondId));

        assignments.Update([first, second], Register, removed.Add);
        Assert.AreEqual(1, assignments.ShortcutFor(first));
        Assert.AreEqual(secondId, ids[2]);
    }

    [TestMethod]
    public void OnlyTheSoleActiveMonitorIsIneligible()
    {
        var first = new MonitorIdentity(1, 0, 1, "first");
        var second = new MonitorIdentity(1, 0, 2, "second");
        CollectionAssert.AreEqual(new MonitorIdentity?[] { null, second },
            MonitorHotkeys.EligibleMonitors([(first, true), (second, false)]));
        CollectionAssert.AreEqual(new MonitorIdentity?[] { first, second },
            MonitorHotkeys.EligibleMonitors([(first, true), (second, true)]));
        CollectionAssert.AreEqual(new MonitorIdentity?[] { first, null },
            MonitorHotkeys.EligibleMonitors([(first, false), (second, true)]));
    }
}
