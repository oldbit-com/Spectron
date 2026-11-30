using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OldBit.Spectron.Emulation;
using OldBit.Spectron.Emulation.DependencyInjection;
using OldBit.Spectron.Emulation.Devices.Keyboard;
using OldBit.Spectron.Emulation.Rom;
using OldBit.Spectron.Emulation.Rzx;
using OldBit.Spectron.Emulation.Snapshot;
using OldBit.Spectron.Files.Rzx;

namespace OldBit.Spectron.Emulator.Tests.Rzx;

public sealed class RzxRecorderTests : IDisposable
{
    private const int BootFrames = 120;
    private const Word CodeAddress = 0x8000;

    private readonly ServiceProvider _provider;
    private readonly Emulation.Emulator _emulator;

    public RzxRecorderTests()
    {
        var services = new ServiceCollection();

        services.AddEmulation();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        _provider = services.BuildServiceProvider();
        _emulator = _provider.GetRequiredService<EmulatorFactory>().Create(ComputerType.Spectrum48K, RomType.Original);

        RunFrames(_emulator, BootFrames);
    }

    [Fact]
    public void Stop_ShouldContainSnapshotAndFrames()
    {
        var recorder = CreateRecorder();

        recorder.Start();
        RunFrames(_emulator, 10);
        var recording = recorder.Stop();

        recorder.IsRecording.ShouldBeFalse();
        recording.Creator!.CreatorName.ShouldBe("Spectron");
        recording.Snapshots.Count.ShouldBe(1);
        recording.Snapshots[0].Extension.ShouldBe("szx");
        recording.Snapshots[0].Data.ShouldNotBeEmpty();
        recording.Snapshots[0].Recording.Frames.Count.ShouldBe(10);
        recording.Snapshots[0].Recording.Frames.ShouldAllBe(frame => frame.FetchCounter > 0);
    }

    [Fact]
    public void Recording_ShouldCaptureKeyboardPortReads()
    {
        var recorder = CreateRecorder();

        recorder.Start();
        RunFrames(_emulator, 5);
        var recording = recorder.Stop();

        // The ROM interrupt routine scans the 8 keyboard half rows, no key is pressed
        var frames = recording.Snapshots[0].Recording.Frames;
        frames.ShouldAllBe(frame => frame.InValues.Count > 0);
        frames.SelectMany(frame => frame.InValues).ShouldAllBe(value => (value & 0x1F) == 0x1F);
    }

    [Fact]
    public void Playback_ShouldReproduceRecordedBasicSession()
    {
        var recorder = CreateRecorder();

        recorder.Start();
        RunFrames(_emulator, 10);

        // Type P (PRINT keyword), 1, ENTER
        TypeKey(SpectrumKey.P);
        TypeKey(SpectrumKey.D1);
        TypeKey(SpectrumKey.Enter);
        RunFrames(_emulator, 20);

        var recording = recorder.Stop();

        ShouldMatchPlayback(recording);
    }

    [Fact]
    public void Playback_WhenInterruptAcceptedLateInInterruptWindow_ShouldReproduceRecording()
    {
        // loop: DI; IN A,(FE); EI; NOP; JR loop
        // Interrupts are disabled for part of the loop, so INT is often accepted after EI within
        // the interrupt window, not at the start of the frame
        WriteCode(0xF3, 0xDB, 0xFE, 0xFB, 0x00, 0x18, 0xF9);
        _emulator.Cpu.Registers.PC = CodeAddress;

        var lateInterrupts = 0;
        _emulator.Cpu.InterruptAccepted += () =>
        {
            if (_emulator.Cpu.Clock.FrameFetches > 0)
            {
                lateInterrupts += 1;
            }
        };

        var recorder = CreateRecorder();

        recorder.Start();
        RunFrames(_emulator, 50);
        var recording = recorder.Stop();

        lateInterrupts.ShouldBeGreaterThan(0);
        ShouldMatchPlayback(recording);
    }

    [Fact]
    public void Playback_WhenCpuIsHalted_ShouldReproduceRecording()
    {
        // loop: EI; HALT; JR loop
        WriteCode(0xFB, 0x76, 0x18, 0xFC);
        _emulator.Cpu.Registers.PC = CodeAddress;

        var recorder = CreateRecorder();

        recorder.Start();
        RunFrames(_emulator, 20);
        var recording = recorder.Stop();

        ShouldMatchPlayback(recording);
    }

    [Fact]
    public void Reset_WhileRecording_ShouldAddSnapshot()
    {
        var recorder = CreateRecorder();

        recorder.Start();
        RunFrames(_emulator, 10);
        _emulator.Reset();
        RunFrames(_emulator, 10);
        var recording = recorder.Stop();

        recording.Snapshots.Count.ShouldBe(2);
        recording.Snapshots.ShouldAllBe(snapshot => snapshot.Recording.Frames.Count > 0);

        ShouldMatchPlayback(recording);
    }

    private RzxRecorder CreateRecorder() => new(_emulator, _provider.GetRequiredService<SnapshotManager>(), string.Empty);

    private void ShouldMatchPlayback(RzxFile recording)
    {
        var controller = new RzxPlayer(_provider.GetRequiredService<SnapshotManager>(), recording);
        var playback = controller.Emulator;

        var frames = 0;
        while (controller.IsPlaybackActive && frames++ < 10_000)
        {
            playback.RunFrame();
        }

        controller.IsPlaybackActive.ShouldBeFalse();

        // Playback triggers INT after the last frame
        _emulator.Cpu.TriggerInt(0xFF);

        var expected = _emulator.Cpu.Registers;
        var actual = playback.Cpu.Registers;

        actual.PC.ShouldBe(expected.PC);
        actual.SP.ShouldBe(expected.SP);
        actual.AF.ShouldBe(expected.AF);
        actual.BC.ShouldBe(expected.BC);
        actual.DE.ShouldBe(expected.DE);
        actual.HL.ShouldBe(expected.HL);
        actual.IX.ShouldBe(expected.IX);
        actual.IY.ShouldBe(expected.IY);
        actual.R.ShouldBe(expected.R);
        playback.Cpu.IFF1.ShouldBe(_emulator.Cpu.IFF1);

        for (var address = 0x4000; address <= 0xFFFF; address++)
        {
            if (playback.Memory.Read((Word)address) != _emulator.Memory.Read((Word)address))
            {
                Assert.Fail($"Memory differs at {address:X4}");
            }
        }
    }

    private void TypeKey(SpectrumKey key)
    {
        _emulator.KeyboardState.KeyDown([key]);
        RunFrames(_emulator, 5);
        _emulator.KeyboardState.KeyUp([key]);
        RunFrames(_emulator, 5);
    }

    private void WriteCode(params byte[] code)
    {
        for (var i = 0; i < code.Length; i++)
        {
            _emulator.Memory.Write((Word)(CodeAddress + i), code[i]);
        }
    }

    private static void RunFrames(Emulation.Emulator emulator, int count)
    {
        for (var i = 0; i < count; i++)
        {
            emulator.RunFrame();
        }
    }

    public void Dispose() => _provider.Dispose();
}
