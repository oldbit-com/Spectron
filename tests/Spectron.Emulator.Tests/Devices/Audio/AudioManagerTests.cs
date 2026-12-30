using OldBit.Spectron.Emulation;
using OldBit.Spectron.Emulation.Devices.Audio;

namespace OldBit.Spectron.Emulator.Tests.Devices.Audio;

public class AudioManagerTests
{
    [Fact]
    public void AudioManager_ShouldCreateCorrectly()
    {
        var clock = new EmulatorClock(Hardware.Spectrum128K.TicksPerFrame);
        var audionManager = new AudioManager(clock, null, Hardware.Spectrum128K, port => (port & 0x01) == 0);

        audionManager.IsAySupported.ShouldBeTrue();
        audionManager.StereoMode.ShouldBe(StereoMode.Mono);

        audionManager.IsBeeperEnabled.ShouldBeFalse();
        audionManager.IsAyEnabled.ShouldBeFalse();
    }

    [Fact]
    public void WhenAyHoldsLevel_AndBeeperIsSilent_ShouldMixConstantSamples()
    {
        AudioManager.UseSilentAudioPlayer = true;

        var hardware = Hardware.Spectrum128K;
        var clock = new EmulatorClock(hardware.TicksPerFrame);
        var audioManager = new AudioManager(clock, null, hardware, port => (port & 0x01) == 0)
        {
            IsBeeperEnabled = true,
            IsAyEnabled = true
        };

        // Mixer: tone and noise disabled on all channels, volume 15, so the AY sits on a constant level
        WriteAyRegister(audioManager, 7, 0x3F);
        WriteAyRegister(audioManager, 8, 15);
        WriteAyRegister(audioManager, 9, 15);
        WriteAyRegister(audioManager, 10, 15);

        var samples = new List<short>();

        // The beeper and the AY count samples separately, so some frames end with one more beeper sample.
        // Those must keep the AY level too.
        for (var frame = 0; frame < 500; frame++)
        {
            audioManager.NewFrame();
            clock.AddTicks(hardware.TicksPerFrame + frame % 23);

            var audioBuffer = audioManager.EndFrame();
            clock.NewFrame(hardware.TicksPerFrame);

            for (var i = 0; i < audioBuffer.Count; i += 2)
            {
                samples.Add((short)(audioBuffer.Buffer[i] | (audioBuffer.Buffer[i + 1] << 8)));
            }
        }

        audioManager.Stop();

        // Each of the three channels is truncated to int, so the mix may differ by up to three.
        var level = samples[0];
        level.ShouldBeGreaterThan((short)0);
        samples.ShouldAllBe(sample => Math.Abs(sample - level) <= 3);
    }

    [Fact]
    public void WhenAyAndBeeperExceedSampleRange_ShouldNotWrapAround()
    {
        AudioManager.UseSilentAudioPlayer = true;

        var hardware = Hardware.Spectrum128K;
        var clock = new EmulatorClock(hardware.TicksPerFrame);
        var audioManager = new AudioManager(clock, null, hardware, port => (port & 0x01) == 0)
        {
            IsBeeperEnabled = true,
            IsAyEnabled = true
        };

        WriteAyRegister(audioManager, 7, 0x3F);
        WriteAyRegister(audioManager, 8, 15);
        WriteAyRegister(audioManager, 9, 15);
        WriteAyRegister(audioManager, 10, 15);

        // Skip the first frame, where the AY starts
        RunFrame();

        var samples = RunFrame(() => audioManager.Beeper.WritePort(0xFE, 0x08));

        audioManager.Stop();

        samples.Max().ShouldBe(short.MaxValue);
        samples.Min().ShouldBeGreaterThan((short)0);

        List<short> RunFrame(Action? action = null)
        {
            audioManager.NewFrame();
            action?.Invoke();
            clock.AddTicks(hardware.TicksPerFrame);

            var audioBuffer = audioManager.EndFrame();
            clock.NewFrame(hardware.TicksPerFrame);

            return Enumerable.Range(0, audioBuffer.Count / 2)
                .Select(i => BitConverter.ToInt16(audioBuffer.Buffer, i * 2))
                .ToList();
        }
    }

    private static void WriteAyRegister(AudioManager audioManager, byte register, byte value)
    {
        audioManager.Ay.WritePort(0xFFFD, register);
        audioManager.Ay.WritePort(0xBFFD, value);
    }
}