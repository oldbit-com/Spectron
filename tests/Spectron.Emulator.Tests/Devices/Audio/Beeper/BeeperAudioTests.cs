using OldBit.Spectron.Emulation;
using OldBit.Spectron.Emulation.Devices.Audio.Beeper;

namespace OldBit.Spectron.Emulator.Tests.Devices.Audio.Beeper;

public class BeeperAudioTests
{
    private const int SamplesPerFrame = 882;
    private const byte Mic = 0x08;
    private const byte Ear = 0x10;

    private readonly HardwareSettings _hardware = Hardware.Spectrum48K;
    private readonly EmulatorClock _clock;
    private readonly BeeperAudio _beeper;

    public BeeperAudioTests()
    {
        _clock = new EmulatorClock(_hardware.TicksPerFrame);
        _clock.NewFrame(_hardware.TicksPerFrame);

        _beeper = new BeeperAudio(_clock, (double)_hardware.TicksPerFrame / SamplesPerFrame, _hardware.ClockMhz);
    }

    [Theory]
    [InlineData(Mic)]
    [InlineData(Ear)]
    [InlineData(Mic | Ear)]
    public void WhenOutputIsHeldAfterSound_ShouldFadeToSilence(byte heldOutput)
    {
        var sound = RunFrame(() =>
        {
            for (var i = 0; i < 20; i++)
            {
                _beeper.Update(i % 2 == 0 ? (byte)(Mic | Ear) : Mic);
                _clock.AddTicks(1000);
            }

            _beeper.Update(heldOutput);
        });

        sound.Min().ShouldBeLessThan(-4000);

        Repeat.Run(10, () => RunFrame());

        RunFrame().ShouldAllBe(sample => sample == 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(40)]
    [InlineData(60)]
    public void WhenPulseIsShorterThanSample_ShouldNotBeLost(int offset)
    {
        var samples = RunFrame(() =>
        {
            _clock.AddTicks(10000 + offset);
            _beeper.Update(Mic | Ear);
            _clock.AddTicks(20);
            _beeper.Update(0);
        });

        samples.Min().ShouldBeLessThan(-300);
    }

    [Fact]
    public void WhenOutputChangesFasterThanSampleRate_ShouldNotAddAudibleTones()
    {
        // 87.5 kHz square wave, far above what can be heard
        void Toggle()
        {
            for (var i = 0; _clock.FrameTicks < _hardware.TicksPerFrame - 20; i++)
            {
                _beeper.Update(i % 2 == 0 ? (byte)(Mic | Ear) : (byte)0);
                _clock.AddTicks(20);
            }
        }

        Repeat.Run(10, () => RunFrame(Toggle));

        // Without averaging, this is as loud as a normal sound
        var samples = RunFrame(Toggle);
        (samples.Max() - samples.Min()).ShouldBeLessThan(1000);
    }

    [Fact]
    public void WhenPreviousFramesWereNotPlayed_ShouldIgnoreThem()
    {
        var expected = RunFrame(PlayTone);
        _beeper.Reset();

        // The frame is not ended when the audio is muted
        Repeat.Run(5, () =>
        {
            _beeper.NewFrame();
            PlayTone();
            _clock.AddTicks(_hardware.TicksPerFrame - _clock.FrameTicks);
            _clock.NewFrame(_hardware.TicksPerFrame);
        });

        RunFrame(PlayTone).ShouldBe(expected);

        void PlayTone()
        {
            for (var i = 0; i < 30; i++)
            {
                _beeper.Update(i % 3 == 0 ? (byte)(Mic | Ear) : (byte)0);
                _clock.AddTicks(2000);
            }
        }
    }

    [Fact]
    public void WhenFramesOverrun_ShouldNotCountOverrunTicksTwice()
    {
        const int frames = 500;
        var count = 0;

        for (var i = 0; i < frames; i++)
        {
            // Every frame ends 10 ticks late and the clock carries them over to the next one
            count += RunFrame(() => _beeper.Update(i % 2 == 0 ? Ear : (byte)0), overrun: 10).Count;
        }

        count.ShouldBeInRange(frames * SamplesPerFrame, frames * SamplesPerFrame + 2);
    }

    private List<int> RunFrame(Action? action = null, int overrun = 0)
    {
        _beeper.NewFrame();
        action?.Invoke();
        _clock.AddTicks(_hardware.TicksPerFrame + overrun - _clock.FrameTicks);
        _beeper.EndFrame();
        _clock.NewFrame(_hardware.TicksPerFrame);

        return Enumerable.Range(0, _beeper.Samples.Count).Select(i => _beeper.Samples[i]).ToList();
    }
}
