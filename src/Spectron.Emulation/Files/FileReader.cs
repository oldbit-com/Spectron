namespace OldBit.Spectron.Emulation.Files;

public static class FileReader
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    public static Task<MemoryStream> ReadAsync(string filePath, TimeSpan? timeout = null) =>
        RunAsync(filePath, () => new MemoryStream(File.ReadAllBytes(filePath), writable: false), timeout);

    public static async Task<bool> ExistsAsync(string filePath, TimeSpan? timeout = null)
    {
        try
        {
            return await RunAsync(filePath, () => File.Exists(filePath), timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    internal static async Task<T> RunAsync<T>(string filePath, Func<T> action, TimeSpan? timeout)
    {
        var task = Task.Run(action);

        try
        {
            return await task.WaitAsync(timeout ?? DefaultTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The blocked call can't be cancelled; observe its eventual failure so it isn't reported as unobserved.
            _ = task.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);

            throw new TimeoutException(
                $"Timed out accessing '{filePath}'. The location may be unavailable, for example a disconnected network share.");
        }
    }
}
