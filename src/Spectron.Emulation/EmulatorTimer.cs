using System.Diagnostics;
using OldBit.Spectron.Emulation.Platforms;

namespace OldBit.Spectron.Emulation;

/// <summary>
/// Custom timer that supports more accurate timing than the built-in .NET timer.
/// Standard timer does not have enough accuracy for the emulator.
/// </summary>
internal sealed class EmulatorTimer : IDisposable
{
    // Being late by more than this many intervals is not caught up, e.g. after a long stall
    private const int MaxLateIntervals = 2;

    private readonly Thread _worker;
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private readonly ManualResetEventSlim _stoppedEvent = new(initialState: false);
    private readonly ManualResetEventSlim _pausedEvent = new(initialState: false);
    private readonly TimerResolutionScope _timerResolutionScope;

    private volatile bool _isDisposed;

    internal bool IsPaused { get; private set; }
    internal ThreadPriority Priority { get; set; } = ThreadPriority.AboveNormal;

    internal TimeSpan Interval { get; set; } = TimeSpan.FromMilliseconds(20);

    internal event EventHandler? Elapsed;

    internal EmulatorTimer()
    {
        _timerResolutionScope = new TimerResolutionScope();

        _worker = new Thread(Worker)
        {
            IsBackground = true,
            Priority = Priority,
            Name = "Emulator Timer"
        };
    }

    internal void Start() => _worker.Start();

    internal void Stop()
    {
        _cancellationTokenSource.Cancel();
        _stoppedEvent.Wait();
    }

    internal void Pause()
    {
        if (_isDisposed)
        {
            return;
        }

        IsPaused = true;

        // Will block the worker thread until it actually enters the pause loop
        _pausedEvent.Reset();

        // Worker not started yet: it will enter the pause loop as soon as it starts.
        // Avoid self-deadlock when pausing from a debugger breakpoint mid-frame.
        if (!_worker.IsAlive || Thread.CurrentThread == _worker)
        {
            return;
        }

        try
        {
            // Wait for the worker thread to enter the pause loop, so we are sure it's paused'
            _pausedEvent.Wait(_cancellationTokenSource.Token);
        }
        catch (OperationCanceledException)
        {
            // Timer is stopping, ignore
        }
    }

    internal void Resume() => IsPaused = false;

    /// <summary>
    /// Gets the time of the next trigger. It is based on when the current trigger was due, not on when it happened,
    /// so a late trigger does not delay all the following ones. Otherwise, the audio player would run out of data.
    /// </summary>
    internal static TimeSpan GetNextTrigger(TimeSpan currentTrigger, TimeSpan elapsed, TimeSpan interval)
    {
        var nextTrigger = currentTrigger + interval;
        var isTooLate = elapsed - nextTrigger > interval * MaxLateIntervals;

        return isTooLate ? elapsed + interval : nextTrigger;
    }

    private void Worker()
    {
        var stopwatch = Stopwatch.StartNew();
        var nextTrigger = TimeSpan.Zero;

        try
        {
            while (!_cancellationTokenSource.IsCancellationRequested)
            {
                if (IsPaused)
                {
                    // Signal the worker thread that it's paused
                    if (!_pausedEvent.IsSet)
                    {
                        _pausedEvent.Set();
                    }

                    Thread.Sleep(100);

                    stopwatch.Restart();
                    nextTrigger = Interval;

                    continue;
                }

                while (!_cancellationTokenSource.IsCancellationRequested)
                {
                    var elapsed = stopwatch.Elapsed;

                    if (elapsed >= nextTrigger)
                    {
                        nextTrigger = GetNextTrigger(nextTrigger, elapsed, Interval);

                        Elapsed?.Invoke(this, EventArgs.Empty);
                        break;
                    }

                    var timeToWait = nextTrigger - elapsed;

                    switch (timeToWait.TotalMilliseconds)
                    {
                        case < 1:
                            Thread.SpinWait(5);
                            break;

                        case < 5:
                            Thread.SpinWait(10);
                            break;

                        case < 10:
                            Thread.SpinWait(25);
                            break;

                        default:
                            Thread.Sleep(Math.Max(1, (int)timeToWait.TotalMilliseconds - 5));
                            break;
                    }
                }
            }
        }
        finally
        {
            stopwatch.Stop();
            _stoppedEvent.Set();
        }
    }

    public void Dispose()
    {
        _isDisposed = true;

        _timerResolutionScope.Dispose();
        _cancellationTokenSource.Dispose();
        _stoppedEvent.Dispose();
        _pausedEvent.Dispose();
    }
}