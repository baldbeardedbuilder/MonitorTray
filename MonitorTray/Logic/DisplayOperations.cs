namespace MonitorTray;

internal sealed class DisplayOperations
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<bool> RunAsync(Func<bool> action)
    {
        await _gate.WaitAsync();
        try
        {
            var result = await Task.Run(action);
            await Task.Delay(500);
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }
}
