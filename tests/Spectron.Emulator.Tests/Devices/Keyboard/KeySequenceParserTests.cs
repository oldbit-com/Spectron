using OldBit.Spectron.Emulation.Devices.Keyboard;
using static OldBit.Spectron.Emulation.Devices.Keyboard.SpectrumKey;

namespace OldBit.Spectron.Emulator.Tests.Devices.Keyboard;

public class KeySequenceParserTests
{
    [Fact]
    public void Characters_ShouldBeSingleKeyPresses()
    {
        ParseKeys("10P").ShouldBe([[D1], [D0], [P]]);
    }

    [Fact]
    public void Letters_ShouldPressSameKeyInEitherCase()
    {
        ParseKeys("pP").ShouldBe([[P], [P]]);
    }

    [Fact]
    public void Symbols_ShouldBePressedTogetherWithSymbolShift()
    {
        ParseKeys("\",").ShouldBe([[SymbolShift, P], [SymbolShift, N]]);
    }

    [Theory]
    [InlineData("A B\nC")]
    [InlineData("A B\r\nC")]
    public void Whitespace_ShouldPressSpaceAndEnter(string text)
    {
        ParseKeys(text).ShouldBe([[A], [Space], [B], [Enter], [C]]);
    }

    [Fact]
    public void Whitespace_WhenIgnored_ShouldNotPressKeys()
    {
        ParseKeys("A B\r\n\tC{SPACE}{ENTER}", ignoreWhitespace: true).ShouldBe([[A], [B], [C], [Space], [Enter]]);
    }

    [Fact]
    public void NumberInBraces_ShouldBePause()
    {
        var steps = KeySequenceParser.Parse("1{500}2");

        steps.Count.ShouldBe(3);
        steps[0].IsPause.ShouldBeFalse();
        steps[1].IsPause.ShouldBeTrue();
        steps[1].PauseMilliseconds.ShouldBe(500);
        steps[2].Keys.ShouldBe([D2]);
    }

    [Fact]
    public void NamesInBraces_ShouldPressKeysTogether()
    {
        ParseKeys("{enter}{LEFT}{CAPS+1}").ShouldBe([[Enter], [CapsShift, D5], [CapsShift, D1]]);
    }

    [Theory]
    [InlineData("1{# Level 1, go!}2")]
    [InlineData("1{#}2")]
    [InlineData("1{# first\nsecond}2")]
    [InlineData("1{# 34{500}{ENTER}5}2")]
    [InlineData("{# before}12{# after}")]
    public void Comment_ShouldNotPressKeys(string text)
    {
        ParseKeys(text).ShouldBe([[D1], [D2]]);
    }

    [Theory]
    [InlineData("{# Level 1}\n1\n{# Level 2}\n2")]
    [InlineData("{# Level 1}\r\n1\r\n{# Level 2}\r\n2")]
    [InlineData("{# Level\n1}\n1\n2{# end}")]
    public void Comment_OnItsOwnLine_ShouldNotPressEnter(string text)
    {
        ParseKeys(text).ShouldBe([[D1], [Enter], [D2]]);
    }

    [Fact]
    public void Comment_AfterKeys_ShouldKeepEnter()
    {
        ParseKeys("1{# Level 1}\n2").ShouldBe([[D1], [Enter], [D2]]);
    }

    [Fact]
    public void Comment_WhenWhitespaceIsIgnored_ShouldNotPressKeys()
    {
        ParseKeys("1 {# Level 1}\n\n2", ignoreWhitespace: true).ShouldBe([[D1], [D2]]);
    }

    [Fact]
    public void HashOutsideBraces_ShouldBeKeyPress()
    {
        ParseKeys("#1").ShouldBe([[SymbolShift, D3], [D1]]);
    }

    [Theory]
    [InlineData("AB\nC{FOO}", "Unknown key 'FOO' in 'FOO' (line 2, column 2).")]
    [InlineData("{500", "Missing closing '}' (line 1, column 1).")]
    [InlineData("1\n2{# Level {1}", "Missing closing '}' of the comment (line 2, column 2).")]
    [InlineData("{# Level 1}\n{FOO}", "Unknown key 'FOO' in 'FOO' (line 2, column 1).")]
    [InlineData("A}", "Character '}' cannot be typed on the Spectrum keyboard (line 1, column 2).")]
    [InlineData("\n{}", "Key combination is empty (line 2, column 1).")]
    public void InvalidText_ShouldReportPosition(string text, string expectedMessage)
    {
        Should.Throw<FormatException>(() => KeySequenceParser.Parse(text)).Message.ShouldBe(expectedMessage);
    }

    private static List<SpectrumKey[]> ParseKeys(string text, bool ignoreWhitespace = false) =>
        KeySequenceParser.Parse(text, ignoreWhitespace).Select(step => step.Keys.ToArray()).ToList();
}
