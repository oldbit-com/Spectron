using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OldBit.Spectron.Emulation;
using OldBit.Spectron.Emulation.DependencyInjection;
using OldBit.Spectron.Emulation.Devices.Keyboard;
using OldBit.Spectron.Emulation.Extensions;
using OldBit.Spectron.Emulation.Rom;

namespace OldBit.Spectron.Emulator.Tests.Devices.Keyboard;

public class KeySequencePlayerTests
{
    private const Word Digits1To5 = 0xF7FE;
    private const byte NoKey = 0xFF;
    private const byte Key1 = 0b1111_1110;
    private const byte Key2 = 0b1111_1101;

    private readonly KeyboardState _keyboardState = new();
    private readonly KeySequencePlayer _player;

    public KeySequencePlayerTests() => _player = new KeySequencePlayer(_keyboardState);

    [Fact]
    public void Keys_ShouldBePressedAndReleasedInOrder()
    {
        _player.Start(KeySequenceParser.Parse("12"));

        RunFrames(11).ShouldBe([..Frames(Key1, 5), ..Frames(NoKey, 6)]);
        RunFrames(11).ShouldBe([..Frames(Key2, 5), ..Frames(NoKey, 6)]);

        _player.Progress.IsPlaying.ShouldBeTrue();
        RunFrames(1).ShouldBe([NoKey]);
        _player.Progress.ShouldBe(new KeySequenceProgress(IsPlaying: false, Position: 2, Count: 2));
    }

    [Theory]
    [InlineData(500, 25)]
    [InlineData(501, 26)]
    [InlineData(20, 1)]
    [InlineData(1, 1)]
    public void Pause_ShouldDelayNextKey(int milliseconds, int expectedFrames)
    {
        _player.Start(KeySequenceParser.Parse($"1{{{milliseconds}}}2"));

        RunFrames(11 + expectedFrames + 1).ShouldBe([..Frames(Key1, 5), ..Frames(NoKey, 6 + expectedFrames), Key2]);
    }

    [Fact]
    public void Stop_ShouldReleasePressedKeys()
    {
        _player.Start(KeySequenceParser.Parse("12"));
        RunFrames(2);

        _player.Stop();

        _keyboardState.Read(Digits1To5).ShouldBe(NoKey);
        _player.Progress.ShouldBe(new KeySequenceProgress(IsPlaying: false, Position: 1, Count: 2));
        RunFrames(20).ShouldAllBe(state => state == NoKey);
    }

    [Fact]
    public void Start_WhenPlaying_ShouldReplaceSequence()
    {
        _player.Start(KeySequenceParser.Parse("11"));
        RunFrames(2);

        _player.Start(KeySequenceParser.Parse("2"));

        RunFrames(6).ShouldBe([..Frames(Key2, 5), NoKey]);
    }

    [Fact]
    public void Emulator_ShouldReceiveTypedKeys()
    {
        using var provider = CreateProvider();
        var emulator = CreateBootedEmulator(provider);

        // P is the PRINT keyword. The repeated letters need a long enough gap to register twice.
        emulator.KeySequencePlayer.Start(KeySequenceParser.Parse("P\"aab, b\""));

        while (emulator.KeySequencePlayer.Progress.IsPlaying)
        {
            emulator.RunFrame();
        }

        var editLine = emulator.Memory.ReadWord(0x5C59);
        var typed = Enumerable.Range(0, 9).Select(i => emulator.Memory.Read((Word)(editLine + i))).ToArray();

        typed.ShouldBe([0xF5, .."\"aab, b\""u8]);
    }

    [Fact]
    public void Emulator_WhenReset_ShouldStopPlaying()
    {
        using var provider = CreateProvider();
        var emulator = CreateBootedEmulator(provider);

        emulator.KeySequencePlayer.Start(KeySequenceParser.Parse("12"));
        emulator.RunFrame();

        emulator.Reset();

        emulator.KeySequencePlayer.Progress.IsPlaying.ShouldBeFalse();
        emulator.KeyboardState.Read(Digits1To5).ShouldBe(NoKey);
    }

    private static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();

        services.AddEmulation();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        return services.BuildServiceProvider();
    }

    private static Emulation.Emulator CreateBootedEmulator(ServiceProvider provider)
    {
        var emulator = provider.GetRequiredService<EmulatorFactory>().Create(ComputerType.Spectrum48K, RomType.Original);

        for (var i = 0; i < 120; i++)
        {
            emulator.RunFrame();
        }

        return emulator;
    }

    private byte[] RunFrames(int count) => Enumerable.Range(0, count).Select(_ =>
    {
        _player.NewFrame();

        return _keyboardState.Read(Digits1To5);
    }).ToArray();

    private static IEnumerable<byte> Frames(byte state, int count) => Enumerable.Repeat(state, count);
}
