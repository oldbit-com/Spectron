using OldBit.Spectron.Emulation;

namespace OldBit.Spectron.Emulator.Tests;

public class EmulatorTimerTests
{
    [Fact]
    public async Task Pause_BeforeStart_ShouldKeepTimerPaused()
    {
        using var timer = new EmulatorTimer { Interval = TimeSpan.FromMilliseconds(5) };
        var elapsedCount = 0;
        timer.Elapsed += (_, _) => Interlocked.Increment(ref elapsedCount);

        try
        {
            timer.Pause();
            timer.Start();

            await Task.Delay(150, TestContext.Current.CancellationToken);

            timer.IsPaused.ShouldBeTrue();
            elapsedCount.ShouldBe(0);
        }
        finally
        {
            timer.Stop();
        }
    }

    [Fact]
    public async Task Resume_AfterPauseBeforeStart_ShouldRunTimer()
    {
        using var timer = new EmulatorTimer { Interval = TimeSpan.FromMilliseconds(5) };
        var elapsedCount = 0;
        timer.Elapsed += (_, _) => Interlocked.Increment(ref elapsedCount);

        try
        {
            timer.Pause();
            timer.Start();
            timer.Resume();

            await Task.Delay(300, TestContext.Current.CancellationToken);

            elapsedCount.ShouldBeGreaterThan(0);
        }
        finally
        {
            timer.Stop();
        }
    }

    [Theory]
    [InlineData(100, 100, 120)]     // On time
    [InlineData(100, 107, 120)]     // Late, the next one is still due at the original time
    [InlineData(100, 155, 120)]     // Missed the next one too, so it triggers straight away
    [InlineData(100, 160, 120)]     // The most that is caught up
    [InlineData(100, 161, 181)]     // Too late to catch up, starts again from now
    public void GetNextTrigger_ShouldCatchUpWhenLate(int currentTrigger, int elapsed, int expected)
    {
        var nextTrigger = EmulatorTimer.GetNextTrigger(
            TimeSpan.FromMilliseconds(currentTrigger),
            TimeSpan.FromMilliseconds(elapsed),
            TimeSpan.FromMilliseconds(20));

        nextTrigger.ShouldBe(TimeSpan.FromMilliseconds(expected));
    }

    [Fact]
    public void GetNextTrigger_WhenRunningAtMaximumSpeed_ShouldTriggerImmediately()
    {
        var elapsed = TimeSpan.FromMilliseconds(500);

        var nextTrigger = EmulatorTimer.GetNextTrigger(TimeSpan.FromMilliseconds(100), elapsed, TimeSpan.Zero);

        nextTrigger.ShouldBe(elapsed);
    }
}
