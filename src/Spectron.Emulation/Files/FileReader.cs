namespace OldBit.Spectron.Emulation.Files;

/// <summary>
/// Reads files on a background thread and gives up waiting after a timeout. Opening a file on an unreachable
/// network share blocks until the OS gives up on the connection, which can take minutes and can't be cancelled.
/// </summary>
public static class FileReader
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Reads the whole file into memory.
    /// </summary>
    /// <exception cref="TimeoutException">The file could not be read within the timeout.</exception>
    public static Task<MemoryStream> ReadAsync(string filePath, TimeSpan? timeout = null) =>
        RunAsync(filePath, () => new MemoryStream(File.ReadAllBytes(filePath), writable: false), timeout);

    /// <summary>
    /// Checks whether the file exists. Returns false if the check doesn't finish within the timeout.
    /// </summary>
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
