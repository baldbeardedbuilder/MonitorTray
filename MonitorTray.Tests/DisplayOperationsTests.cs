namespace MonitorTray.Tests;

[TestClass]
public class DisplayOperationsTests
{
    [TestMethod]
    public async Task OperationsReadStateAfterThePreviousOperation()
    {
        var operations = new DisplayOperations();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var state = 0;
        var first = operations.RunAsync(() =>
        {
            entered.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
            state++;
            return true;
        });
        await entered.Task;
        var second = operations.RunAsync(() =>
        {
            var previous = state;
            state = previous + 1;
            return previous == 1;
        });
        try
        {
            await Task.Delay(100);
            Assert.IsFalse(second.IsCompleted);
        }
        finally
        {
            release.Set();
        }
        Assert.IsTrue(await first);
        Assert.IsTrue(await second);
        Assert.AreEqual(2, state);
    }

    [TestMethod]
    public async Task FailedOperationReleasesGate()
    {
        var operations = new DisplayOperations();
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => operations.RunAsync(() => throw new InvalidOperationException()));
        Assert.IsTrue(await operations.RunAsync(() => true));
    }
}
