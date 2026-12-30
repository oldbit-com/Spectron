using OldBit.Spectron.Emulation;
using OldBit.Spectron.Emulation.Devices.Audio.AY;

namespace OldBit.Spectron.Emulator.Tests.Devices.Audio.AY;

public class AyAudioTests
{
    private const int SamplesPerFrame = 882;

    [Theory]
    [InlineData(15)]
    [InlineData(12)]
    [InlineData(8)]
    public void WhenChannelsHoldLevel_Spectrum48K_ShouldProduceConstantSamples(int volume) =>
        AssertConstantSamples(Hardware.Spectrum48K, volume);

    [Theory]
    [InlineData(15)]
    [InlineData(12)]
    [InlineData(8)]
    public void WhenChannelsHoldLevel_Spectrum128K_ShouldProduceConstantSamples(int volume) =>
        AssertConstantSamples(Hardware.Spectrum128K, volume);

    [Fact]
    public void WhenFramesOverrun_ShouldNotCountOverrunTicksTwice()
    {
        const int frames = 500;

        var hardware = Hardware.Spectrum128K;
        var clock = new EmulatorClock(hardware.TicksPerFrame);
        clock.NewFrame(hardware.TicksPerFrame);

        var ay = new AyDevice { IsEnabled = true };
        var ayAudio = new AyAudio(clock, ay, (double)hardware.TicksPerFrame / SamplesPerFrame);
        var count = 0;

        for (var frame = 0; frame < frames; frame++)
        {
            ayAudio.NewFrame();

            // Every frame ends 10 ticks late and the clock carries them over to the next one
            clock.AddTicks(hardware.TicksPerFrame + 10 - clock.FrameTicks);
            ayAudio.EndFrame();
            clock.NewFrame(hardware.TicksPerFrame);

            count += ay.ChannelA.Samples.Count;
        }

        count.ShouldBeInRange(frames * SamplesPerFrame, frames * SamplesPerFrame + 2);
    }

    private static void AssertConstantSamples(HardwareSettings hardware, int volume)
    {
        var clock = new EmulatorClock(hardware.TicksPerFrame);
        var ay = new AyDevice { IsEnabled = true };
        var ayAudio = new AyAudio(clock, ay, (double)hardware.TicksPerFrame / SamplesPerFrame);

        HoldLevel(ay, volume);

        var samples = new List<int>();

        for (var frame = 0; frame < 100; frame++)
        {
            ayAudio.NewFrame();
            clock.AddTicks(hardware.TicksPerFrame);
            ayAudio.EndFrame();
            clock.NewFrame(hardware.TicksPerFrame);

            for (var i = 0; i < ay.ChannelA.Samples.Count; i++)
            {
                samples.Add(ay.ChannelA.Samples[i]);
            }
        }

        // Samples are truncated to int, so they may differ by one from each other.
        var level = samples[0];
        level.ShouldBeGreaterThan(0);
        samples.ShouldAllBe(sample => Math.Abs(sample - level) <= 1);
    }

    private static void HoldLevel(AyDevice ay, int volume)
    {
        // Mixer: tone and noise disabled on all channels, so the volume registers set a constant level
        WriteRegister(ay, 7, 0x3F);
        WriteRegister(ay, 8, (byte)volume);
        WriteRegister(ay, 9, (byte)volume);
        WriteRegister(ay, 10, (byte)volume);
    }

    private static void WriteRegister(AyDevice ay, byte register, byte value)
    {
        ay.WritePort(0xFFFD, register);
        ay.WritePort(0xBFFD, value);
    }
}
