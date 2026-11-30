namespace OldBit.Spectron.Emulation.Devices.Memory;

/// <summary>
/// Memory for the Spectrum 128k. It supports paging and screen switching.
/// </summary>
internal sealed class Memory128K : IEmulatorMemory
{
    internal const int ScreenBank1 = 5;
    internal const int ScreenBank2 = 7;

    private const byte RomSelectBit = 0b00010000;
    private const byte PagingDisableBit = 0b00100000;
    private const byte ShadowScreenSelectBit = 0b00001000;
    private const byte RamBankMask = 0b00000111;

    private byte[] _activeScreen;
    private IRomMemory _activeRom;
    private byte[] _activeRam;
    private bool _isPagingDisabledUntilReset;

    internal delegate void BankPagedEvent(int bankId);
    internal event BankPagedEvent? RamBankPaged;
    internal event BankPagedEvent? ScreenBankPaged;

    internal byte[][] Banks { get; } = new byte[8][];
    internal byte LastPagingModeValue { get; private set; }
    internal IRomMemory RomBank0 { get; }
    internal IRomMemory RomBank1 { get; }
    internal ReadOnlySpan<byte> Rom => _activeRom.Memory;

    public IRomMemory OriginalRom => RomBank1;
    public RomBank RomBank { get; private set; } = RomBank.Bank0;

    internal Memory128K(byte[] romBank0, byte[] romBank1)
    {
        RomBank0 = new RomMemory(romBank0);
        RomBank1 = new RomMemory(romBank1);

        for (var bank = 0; bank < Banks.Length; bank++)
        {
            Banks[bank] = new byte[0x4000];
        }

        _activeRom = RomBank0;
        _activeScreen = Banks[5];
        _activeRam = Banks[0];
    }

    public byte Read(Word address) => address switch
    {
        < 0x4000 => _activeRom.Read(address),
        < 0x8000 => Banks[5][address - 0x4000],
        < 0xC000 => Banks[2][address - 0x8000],
        _ => _activeRam[address - 0xC000]
    };

    public void Write(Word address, byte data)
    {
        if (address < 0x4000)
        {
            _activeRom.Write(address, data);

            return;
        }

        var (bank, relativeAddress) = address switch
        {
            < 0x8000 => (Banks[5], (Word)(address - 0x4000)),
            < 0xC000 => (Banks[2], (Word)(address - 0x8000)),
            _ => (_activeRam, (Word)(address - 0xC000))
        };

        if (bank[relativeAddress] == data)
        {
            return;
        }

        bank[relativeAddress] = data;

        MemoryUpdated?.Invoke(address, data);
    }

    public bool IsShadowRomActive { get; private set; }

    public void ShadowRom(IRomMemory? shadowRom)
    {
        IsShadowRomActive = shadowRom != null;

        if (shadowRom != null)
        {
            _activeRom = shadowRom;

            return;
        }

        // Unpaging always returns to ROM 1 (48 BASIC), so RomBank must reflect it.
        // Otherwise, it can remain Bank0 while ROM 1 is active, e.g., after the DivMMC
        // or Interface 1 shadow ROM is unpaged during reset.
        RomBank = RomBank.Bank1;
        _activeRom = RomBank1;
    }

    public event MemoryUpdatedEvent? MemoryUpdated;

    public void WritePort(Word address, byte data)
    {
        if (!IsPagingPortAddress(address))
        {
            return;
        }

        SetPagingMode(data);
    }

    public void Reset()
    {
        _isPagingDisabledUntilReset = false;
        IsShadowRomActive = false;

        RomBank = RomBank.Bank0;
        _activeRom = RomBank0;
        _activeScreen = Banks[5];
        _activeRam = Banks[0];
    }

    public byte ReadScreen(Word address) => _activeScreen[address];

    public bool IsScreenPaged => ReferenceEquals(_activeRam, Banks[ScreenBank1]) ||
                                 ReferenceEquals(_activeRam, Banks[ScreenBank2]);

    internal byte[][] ActiveBanks => [_activeRom.Memory, Banks[5], Banks[2], _activeRam];

    // Port 0x7FFD is decoded as: A15=0 & A1=0 hence 0x8002
    private static bool IsPagingPortAddress(Word address) => (address & 0x8002) == 0;

    internal void SetPagingMode(byte pagingMode)
    {
        if (_isPagingDisabledUntilReset)
        {
            return;
        }

        LastPagingModeValue = pagingMode;

        _isPagingDisabledUntilReset = (pagingMode & PagingDisableBit) != 0;

        SelectActiveRomBank(pagingMode);
        SelectActiveScreenBank(pagingMode);
        SelectActiveRamBank(pagingMode);
    }

    private void SelectActiveRomBank(byte pagingMode)
    {
        if (IsShadowRomActive)
        {
            return;
        }

        if ((pagingMode & RomSelectBit) != 0)
        {
            SelectRomBank1();
        }
        else
        {
            SelectRomBank0();
        }
    }

    private void SelectActiveScreenBank(byte pagingMode)
    {
        if ((pagingMode & ShadowScreenSelectBit) != 0)
        {
            SelectShadowScreen();
        }
        else
        {
            SelectNormalScreen();
        }
    }

    private void SelectActiveRamBank(byte pagingMode)
    {
        var bankId = pagingMode & RamBankMask;
        var bank = Banks[bankId];

        if (ReferenceEquals(_activeRam, bank))
        {
            return;
        }

        _activeRam = bank;

        RamBankPaged?.Invoke(bankId);
    }

    private void SelectRomBank1()
    {
        if (ReferenceEquals(_activeRom, RomBank1))
        {
            return;
        }

        RomBank = RomBank.Bank1;
        _activeRom = RomBank1;
    }

    private void SelectRomBank0()
    {
        if (ReferenceEquals(_activeRom, RomBank0))
        {
            return;
        }

        RomBank = RomBank.Bank0;
        _activeRom = RomBank0;
    }

    private void SelectNormalScreen()
    {
        if (ReferenceEquals(_activeScreen, Banks[ScreenBank1]))
        {
            return;
        }

        _activeScreen = Banks[ScreenBank1];

        ScreenBankPaged?.Invoke(ScreenBank1);
    }

    private void SelectShadowScreen()
    {
        if (ReferenceEquals(_activeScreen, Banks[ScreenBank2]))
        {
            return;
        }

        _activeScreen = Banks[ScreenBank2];

        ScreenBankPaged?.Invoke(ScreenBank2);
    }
}