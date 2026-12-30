using OldBit.Spectron.Emulation;
using OldBit.Spectron.Emulation.Devices.Audio.Beeper;

namespace OldBit.Spectron.Emulator.Tests.Devices.Audio.Beeper;

public class LowPassFilterTests
{
    private const int SamplesPerFrame = 882;
    private const double Amplitude = 10000;

    private static readonly double StatesPerSample = (double)Hardware.Spectrum48K.TicksPerFrame / SamplesPerFrame;
    private static readonly float ClockFrequency = Hardware.Spectrum48K.ClockMhz * 1_000_000;

    [Theory]
    [InlineData(500, 0.99, 1.01)]
    [InlineData(2000, 0.97, 1.01)]
    [InlineData(5000, 0.69, 0.73)]      // Cutoff frequency, -3 dB
    [InlineData(12000, 0.0, 0.12)]
    public void ShouldOnlyReduceFrequenciesAboveCutoff(int frequency, double minGain, double maxGain)
    {
        var filter = new LowPassFilter(StatesPerSample, ClockFrequency);
        var sampleRate = ClockFrequency / StatesPerSample;
        var sumOfSquares = 0.0;

        for (var i = 0; i < SamplesPerFrame * 20; i++)
        {
            var sample = (short)(Amplitude * Math.Sin(2 * Math.PI * frequency * i / sampleRate));

            filter.Apply(ref sample);

            // Skip the first half, until the filter settles
            if (i >= SamplesPerFrame * 10)
            {
                sumOfSquares += (double)sample * sample;
            }
        }

        var gain = Math.Sqrt(2 * sumOfSquares / (SamplesPerFrame * 10)) / Amplitude;

        gain.ShouldBeInRange(minGain, maxGain);
    }
}
