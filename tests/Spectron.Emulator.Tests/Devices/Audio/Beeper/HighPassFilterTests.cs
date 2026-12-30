using OldBit.Spectron.Emulation;
using OldBit.Spectron.Emulation.Devices.Audio.Beeper;

namespace OldBit.Spectron.Emulator.Tests.Devices.Audio.Beeper;

public class HighPassFilterTests
{
    private const int SamplesPerFrame = 882;

    private readonly HighPassFilter _filter = new(
        (double)Hardware.Spectrum48K.TicksPerFrame / SamplesPerFrame,
        Hardware.Spectrum48K.ClockMhz * 1_000_000);

    [Theory]
    [InlineData(1783)]
    [InlineData(-10000)]
    public void WhenLevelIsHeld_ShouldFadeToSilence(short level)
    {
        Apply(level).ShouldBe(level);

        Repeat.Run(SamplesPerFrame * 10, () => Apply(level));

        Apply(level).ShouldBe((short)0);
    }

    [Fact]
    public void WhenSignalAlternates_ShouldKeepItsAmplitude()
    {
        var samples = new List<short>();

        // Square wave of about 440 Hz
        for (var i = 0; i < SamplesPerFrame * 20; i++)
        {
            samples.Add(Apply(i / 50 % 2 == 0 ? (short)0 : (short)-10000));
        }

        var settled = samples.Skip(SamplesPerFrame * 10).ToArray();

        (settled.Max() - settled.Min()).ShouldBeInRange(9500, 11500);
        settled.Average(sample => sample).ShouldBeInRange(-100, 100);
    }

    [Fact]
    public void WhenReset_ShouldForgetPreviousLevel()
    {
        Apply(-10000);

        _filter.Reset();

        Apply(0).ShouldBe((short)0);
    }

    private short Apply(short sample)
    {
        _filter.Apply(ref sample);

        return sample;
    }
}
