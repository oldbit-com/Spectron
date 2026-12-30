using OldBit.Spectron.Emulation.Devices.Memory;

namespace OldBit.Spectron.Emulator.Tests.Devices.Memory;

public class Memory128KTests
{
    private readonly byte[] _rom48;
    private readonly byte[] _rom128;

    public Memory128KTests()
    {
        var random = new Random(15001900);

        _rom48 = Enumerable.Repeat(0, 16384).Select(_ => (byte)random.Next(0, 256)).ToArray();
        _rom128 = Enumerable.Repeat(0, 16384).Select(_ => (byte)random.Next(0, 256)).ToArray();
    }

    [Fact]
    public void Rom_ShouldBePopulatedAndDefaultTo128K()
    {
        var memory = new Memory128K(_rom128, _rom48);

        memory.Rom.ToArray().ShouldBeEquivalentTo(_rom128);
    }

    [Fact]
    public void Rom_ShouldBeAbleToSwitchBetweenRoms()
    {
        var memory = new Memory128K(_rom128, _rom48);

        memory.SetPagingMode(0b00010000);
        memory.Rom.ToArray().ShouldBeEquivalentTo(_rom48);

        memory.SetPagingMode(0b00000000);
        memory.Rom.ToArray().ShouldBeEquivalentTo(_rom128);
    }

    [Fact]
    public void Ram_ShouldBeAbleToSwitchScreen()
    {
        var memory = new Memory128K(_rom128, _rom48);
        // Fill standard screen with 0x20
        memory.Fill(0x4000, 0x4000, 0x20);

        // Activate block 7 and fill it with 0x30
        memory.SetPagingMode(7);
        memory.Fill(0xC000, 0x4000, 0x30);

        // Memory should still read as 0x20, also screen bank
        memory.ReadRange(0x4000, 0x4000).ShouldAllBe(x => x == 0x20);
        memory.ReadScreen().ShouldAllBe(x => x == 0x20);

        // Select shadow screen
        memory.SetPagingMode(0b00001000);

        // Memory should still read as 0x20, but now screen should be 0x30 (shadow)
        memory.ReadRange(0x4000, 0x4000).ShouldAllBe(x => x == 0x20);
        memory.ReadScreen().ShouldAllBe(x => x == 0x30);
    }

    [Fact]
    public void Ram_ShouldBeAbleToWriteToBank2()
    {
        var memory = new Memory128K(_rom128, _rom48);
        memory.SetPagingMode(2);

        memory.Fill(0xC000, 0x4000, 0x56);

        // Bank 2 to is always at 0x8000 and now at 0xC000 based on the paging mode
        memory.ReadRange(0x8000, 0x4000).ShouldAllBe(x => x == 0x56);
        memory.ReadRange(0xC000, 0x4000).ShouldAllBe(x => x == 0x56);
    }

    [Fact]
    public void Ram_ShouldBeAbleToWriteToBank5()
    {
        var memory = new Memory128K(_rom128, _rom48);
        memory.SetPagingMode(5);

        memory.Fill(0xC000, 0x4000, 0xAF);

        // Bank 5 to is always at 0x4000 and now at 0xC000 based on the paging mode
        memory.ReadRange(0x4000, 0x4000).ShouldAllBe(x => x == 0xAF);
        memory.ReadRange(0xC000, 0x4000).ShouldAllBe(x => x == 0xAF);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    public void Screen_ShouldBePaged(byte screenBlock)
    {
        var memory = new Memory128K(_rom128, _rom48);
        memory.SetPagingMode(screenBlock);

        memory.IsScreenPaged.ShouldBeTrue();
    }

    [Fact]
    public void Ram_ShouldReadActiveScreen()
    {
        var memory = new Memory128K(_rom128, _rom48);

        memory.SetPagingMode(Memory128K.ScreenBank1);

        memory.Write(0xC000, 0x55);
        memory.Write(0xC001, 0xAA);

        memory.SetPagingMode(Memory128K.ScreenBank2);
        memory.Write(0xC000, 0x77);
        memory.Write(0xC001, 0xBB);

        memory.ReadScreen(0x0000).ShouldBe(0x55);
        memory.ReadScreen(0x0001).ShouldBe(0xAA);
        memory.ReadScreen()[..2].ShouldBe([0x55, 0xAA]);

        memory.SetPagingMode(0b00001000);

        memory.ReadScreen(0x0000).ShouldBe(0x77);
        memory.ReadScreen(0x0001).ShouldBe(0xBB);
        memory.ReadScreen()[..2].ShouldBe([0x77, 0xBB]);
    }

    [Fact]
    public void ShadowRom_ShouldSetIsShadowRomActive()
    {
        var memory = new Memory128K(_rom128, _rom48);

        memory.IsShadowRomActive.ShouldBeFalse();

        memory.ShadowRom(new RomMemory(new byte[16384]));
        memory.IsShadowRomActive.ShouldBeTrue();

        memory.ShadowRom(null);
        memory.IsShadowRomActive.ShouldBeFalse();
    }

    [Fact]
    public void ShadowRom_WhenUnpagedFromRom0_ShouldSelectRomBank1()
    {
        var memory = new Memory128K(_rom128, _rom48);
        memory.RomBank.ShouldBe(RomBank.Bank0);

        memory.ShadowRom(new RomMemory(new byte[16384]));
        memory.ShadowRom(null);

        memory.RomBank.ShouldBe(RomBank.Bank1);
        memory.Rom.ToArray().ShouldBeEquivalentTo(_rom48);
    }

    [Fact]
    public void ShadowRom_WhenUnpagedFromRom0_ShouldAllowSwitchingBackToRom0()
    {
        var memory = new Memory128K(_rom128, _rom48);

        memory.ShadowRom(new RomMemory(new byte[16384]));
        memory.ShadowRom(null);
        memory.SetPagingMode(0b00000000);

        memory.RomBank.ShouldBe(RomBank.Bank0);
        memory.Rom.ToArray().ShouldBeEquivalentTo(_rom128);
    }

    [Fact]
    public void Reset_ShouldClearShadowRom()
    {
        var memory = new Memory128K(_rom128, _rom48);
        memory.ShadowRom(new RomMemory(new byte[16384]));

        memory.Reset();

        memory.IsShadowRomActive.ShouldBeFalse();
        memory.Read(0x0000).ShouldBe(_rom128[0]);
    }
}
