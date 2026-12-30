using Microsoft.Extensions.Logging;
using OldBit.Spectron.Emulation.Commands;
using OldBit.Spectron.Emulation.Devices;
using OldBit.Spectron.Emulation.Devices.Audio;
using OldBit.Spectron.Emulation.Devices.Beta128;
using OldBit.Spectron.Emulation.Devices.DivMmc;
using OldBit.Spectron.Emulation.Devices.DivMmc.RTC;
using OldBit.Spectron.Emulation.Devices.Gamepad;
using OldBit.Spectron.Emulation.Devices.Interface1;
using OldBit.Spectron.Emulation.Devices.Interface1.Microdrives;
using OldBit.Spectron.Emulation.Devices.Joystick;
using OldBit.Spectron.Emulation.Devices.Keyboard;
using OldBit.Spectron.Emulation.Devices.Memory;
using OldBit.Spectron.Emulation.Devices.Mouse;
using OldBit.Spectron.Emulation.Devices.Printer;
using OldBit.Spectron.Emulation.Rom;
using OldBit.Spectron.Emulation.Rzx;
using OldBit.Spectron.Emulation.Screen;
using OldBit.Spectron.Emulation.Screen.Palettes;
using OldBit.Spectron.Emulation.Tape;
using OldBit.Spectron.Emulation.TimeTravel;
using OldBit.Z80Cpu;

namespace OldBit.Spectron.Emulation;

/// <summary>
/// This is the main emulator class that ties everything together.
/// </summary>
public sealed class Emulator
{
    private const int MaxEmulationSpeed = -1;

    private readonly TimeMachine _timeMachine;
    private readonly ILogger _logger;
    private readonly EmulatorTimer _emulationTimer;
    private readonly FloatingBus _floatingBus;
    private readonly ScreenMemoryHandler _screenMemoryHandler;
    private readonly Lock _frameLock = new();
    private readonly bool[] _isRomTrapSupported = new bool[2];

    private bool _hasRomTraps;
    private bool _isFrameInProgress;
    private bool _isStepping;
    private bool _isStepComplete;
    private int _stepInstructionCount;
    private Word _stepStartAddress;
    private bool _invalidateScreen;
    private bool _isAcceleratedTapeSpeed;
    private bool _isNmiRequested;
    private long _ticksSinceReset;

    public delegate void FrameEvent(FrameBuffer frameBuffer, AudioBuffer audioBuffer);
    public event FrameEvent? FrameCompleted;

    /// <summary>
    /// Raised when execution stops before the end of a frame, at a breakpoint or after a step.
    /// The frame is not complete, so <see cref="FrameCompleted"/> is not raised, but the screen
    /// is already drawn up to the current position of the beam.
    /// </summary>
    public event Action? ExecutionStopped;

    public bool IsPaused => _emulationTimer.IsPaused;

    internal bool IsDebuggerBreak { get; private set; }

    public bool IsUlaPlusEnabled
    {
        get => UlaPlus.IsEnabled;
        set => ToggleUlaPlus(value);
    }

    public bool IsFloatingBusEnabled
    {
        set => _floatingBus.IsEnabled = value;
    }

    public KeyboardState KeyboardState { get; }
    public KeySequencePlayer KeySequencePlayer { get; }
    public TapeManager TapeManager { get; }
    public MicrodriveManager MicrodriveManager { get; }
    public DiskDriveManager DiskDriveManager { get; }
    public JoystickManager JoystickManager { get; }
    public AudioManager AudioManager { get; }
    public GamepadManager GamepadManager { get; }
    public MouseManager MouseManager { get; }
    public CommandManager CommandManager { get; }
    public RzxPlayer? RzxPlayer { get; internal set; }
    public RzxRecorder? RzxRecorder { get; private set; }

    public ComputerType ComputerType { get; }
    public RomType RomType { get; }

    public Z80 Cpu { get; }
    internal Ula Ula { get; }
    public IEmulatorMemory Memory { get; }
    public SpectrumBus Bus { get; }
    public DivMmcDevice DivMmc { get; }
    public Beta128Device Beta128 { get; }
    public Interface1Device Interface1 { get; }
    public ZxPrinter Printer { get; }
    public ScreenBuffer ScreenBuffer { get; }
    public EmulatorClock Clock { get; }

    internal UlaPlus UlaPlus { get; }

    internal Emulator(
        EmulatorArgs emulatorArgs,
        HardwareSettings hardware,
        TapeManager tapeManager,
        MicrodriveManager microdriveManager,
        DiskDriveManager diskDriveManager,
        GamepadManager gamepadManager,
        KeyboardState keyboardState,
        TimeMachine timeMachine,
        CommandManager commandManager,
        ILogger logger)
    {
        KeyboardState = keyboardState;
        KeySequencePlayer = new KeySequencePlayer(keyboardState);
        _timeMachine = timeMachine;
        _logger = logger;

        CommandManager = commandManager;
        TapeManager = tapeManager;
        MicrodriveManager = microdriveManager;
        DiskDriveManager = diskDriveManager;
        GamepadManager = gamepadManager;
        ComputerType = emulatorArgs.ComputerType;
        RomType = emulatorArgs.RomType;
        Memory = emulatorArgs.Memory;

        Clock = new EmulatorClock(hardware.TicksPerFrame, emulatorArgs.ClockMultiplier)
        {
            InterruptDuration = hardware.InterruptDuration,
            ContentionProvider = emulatorArgs.ContentionProvider
        };

        Cpu = new Z80(emulatorArgs.Memory, Clock);

        UlaPlus = new UlaPlus();
        ScreenBuffer = new ScreenBuffer(hardware, emulatorArgs.Memory, UlaPlus);

        Ula = ComputerType == ComputerType.Timex2048
            ? new UlaTimex(KeyboardState, ScreenBuffer, Clock, Cpu, TapeManager)
            : new Ula(KeyboardState, ScreenBuffer, Clock, Cpu, TapeManager);

        _screenMemoryHandler = new ScreenMemoryHandler(Memory, ScreenBuffer);
        _screenMemoryHandler.SetScreenMode(Ula as UlaTimex);

        Bus = new SpectrumBus();

        JoystickManager = new JoystickManager(gamepadManager, Bus, KeyboardState);
        MouseManager = new MouseManager(Bus);
        KeyboardState.Reset();
        TapeManager.Attach(Cpu, Memory, hardware);

        _floatingBus = new FloatingBus(hardware, Memory, Clock, Ula.IsUlaPort);

        AudioManager = new AudioManager(Clock, tapeManager.CassettePlayer, hardware, Ula.IsUlaPort);

        DivMmc = new DivMmcDevice(Cpu, Memory, logger);
        Beta128 = new Beta128Device(Cpu, hardware.ClockMhz, Memory, ComputerType, diskDriveManager);
        Interface1 = microdriveManager.CreateDevice(Cpu, Memory);
        Printer = new ZxPrinter();

        AddDevices();
        AddEventHandlers();

        _emulationTimer = new EmulatorTimer();
        _emulationTimer.Elapsed += OnTimerElapsed;
    }

    public void Start()
    {
        AudioManager.Start();
        _emulationTimer.Start();
    }

    public void Shutdown(bool isAppClosing = false)
    {
        AudioManager.Stop();
        _emulationTimer.Stop();
        _emulationTimer.Dispose();

        // The keyboard state is shared with the next emulator, so no key can be left pressed
        KeySequencePlayer.Stop();

        if (isAppClosing)
        {
            GamepadManager.Stop();
        }

        JoystickManager.Stop();
        DivMmc.Stop();
    }

    public void Pause()
    {
        _emulationTimer.Pause();
        _timeMachine.AddEntry(this);
    }

    public void Resume()
    {
        IsDebuggerBreak = false;

        _emulationTimer.Resume();
    }

    public void Reset()
    {
        IsDebuggerBreak = false;
        _isFrameInProgress = false;
        _ticksSinceReset = 0;

        RzxPlayer = null;
        AudioManager.ResetAudio();
        Memory.Reset();
        Cpu.Reset();
        ScreenBuffer.Reset();
        UlaPlus.Reset();
        KeySequencePlayer.Stop();
        KeyboardState.Reset();
        Interface1.Reset();
        DivMmc.Reset();
        Beta128.Reset();
        Ula.Reset();

        RestartRzxRecorder();
    }

    public void Break()
    {
        Cpu.Break();

        IsDebuggerBreak = true;
    }

    /// <summary>
    /// Clears the debugger break without resuming the timer, so frames driven by the caller continue
    /// from where the breakpoint stopped the CPU.
    /// </summary>
    internal void ClearBreak() => IsDebuggerBreak = false;

    /// <summary>
    /// Executes a single instruction. Must be called while the emulator is paused.
    /// The instruction runs through the normal frame loop, so interrupts, ROM traps, the screen and audio
    /// behave as they do when running. When an interrupt is accepted, the step stops at the start of the
    /// interrupt routine. When the CPU is halted, the step runs to the end of the frame.
    /// </summary>
    public void Step()
    {
        lock (_frameLock)
        {
            IsDebuggerBreak = false;

            _isStepping = true;
            _isStepComplete = false;
            _stepInstructionCount = 0;
            _stepStartAddress = Cpu.Registers.PC;

            // With ROM traps the handler is always subscribed
            if (!_hasRomTraps)
            {
                Cpu.BeforeInstruction += BeforeInstruction;
            }

            try
            {
                RunFrameCore();
            }
            finally
            {
                if (!_hasRomTraps)
                {
                    Cpu.BeforeInstruction -= BeforeInstruction;
                }

                _isStepping = false;
                _isStepComplete = false;
            }
        }
    }

    private bool IsStepComplete(Word pc)
    {
        // The first instruction is the one being stepped, unless an interrupt was accepted before it
        if (_stepInstructionCount++ == 0 && pc == _stepStartAddress)
        {
            return false;
        }

        _isStepComplete = true;
        Cpu.Break();

        return true;
    }

    public void RequestNmi() => _isNmiRequested = true;

    public int EmulationSpeed
    {
        set =>
            _emulationTimer.Interval = value == MaxEmulationSpeed ?
                TimeSpan.Zero :
                TimeSpan.FromMilliseconds(20 * (100f / value));
    }

    public void SetPalette(Palette palette)
    {
        SpectrumPalette.SetPalette(palette);
        FastLookup.UpdateAttributeData();
        ScreenBuffer.RefreshBorder();

        _invalidateScreen = true;
    }

    private void OnTimerElapsed(object? sender, EventArgs e)
    {
        if (IsDebuggerBreak)
        {
            return;
        }

        try
        {
            RunFrame();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during frame execution");
        }
    }

    private void AddEventHandlers()
    {
        Cpu.Clock.TicksAdded += (_, previousFrameTicks, _) => ScreenBuffer.UpdateScreen(previousFrameTicks / Clock.Multiplier);
        UlaPlus.ActiveChanged += (_, _) => InvalidateUlaPlus();
        UlaPlus.PaletteChanged += (_, _) => InvalidateUlaPlus();
        Beta128.DiskActivity += _ => DiskDriveManager.OnDiskActivity();
        Cpu.InterruptAccepted += () => RzxRecorder?.InterruptAccepted();

        // ROM traps rely on the original tape routines, so they are only enabled for ROMs that contain them
        // Subscribed first, so the step check runs before breakpoint handlers added later
        _hasRomTraps = DetectRomTrapSupport();

        if (_hasRomTraps)
        {
            Cpu.BeforeInstruction += BeforeInstruction;
        }

        if (Ula is UlaTimex ulaTimex)
        {
            ulaTimex.ScreenModeChanged += (sender, _) =>
                _screenMemoryHandler.SetScreenMode(sender as UlaTimex, Clock.UlaTicks);
        }
    }

    private void AddDevices()
    {
        Bus.AddDevice(Ula);
        Bus.AddDevice(UlaPlus);
        Bus.AddDevice(Memory);
        Bus.AddDevice(AudioManager.Beeper);
        Bus.AddDevice(AudioManager.Ay);
        Bus.AddDevice(Printer);
        Bus.AddDevice(Interface1);
        Bus.AddDevice(DivMmc);
        Bus.AddDevice(Beta128);
        Bus.AddDevice(new RtcDevice(DivMmc));
        Bus.AddDevice(_floatingBus);

        Cpu.AddBus(Bus);
    }

    /// <summary>
    /// Runs a single frame. Frames can be driven by the timer thread and by external controllers
    /// (e.g. MCP tools), so the lock guarantees two frames never execute at the same time.
    /// </summary>
    internal void RunFrame()
    {
        lock (_frameLock)
        {
            RunFrameCore();
        }
    }

    private void RunFrameCore()
    {
        StartFrame();

        if (_isNmiRequested)
        {
            _isNmiRequested = false;

            Cpu.TriggerNmi();

            RzxRecorder?.Restart();
        }

        if (RzxPlayer == null || RzxPlayer.IsPlaybackActive)
        {
            // Run returns early when a breakpoint or a step stops the CPU. It can also return straight away
            // when a break was requested during the last instruction of the previous frame, so keep running.
            do
            {
                Cpu.Run();
            }
            while (!Cpu.Clock.IsFrameComplete && !IsDebuggerBreak && !_isStepComplete);

            if (!Cpu.Clock.IsFrameComplete)
            {
                // The rest of the frame runs when execution continues, without starting a new frame.
                // The screen is drawn up to the beam as ticks are added, the border only when its colour changes.
                _isFrameInProgress = true;
                ScreenBuffer.RefreshBorder(Clock.UlaTicks);
                ExecutionStopped?.Invoke();

                return;
            }
        }

        _isFrameInProgress = false;

        EndFrame();

        if (!_invalidateScreen)
        {
            return;
        }

        ScreenBuffer.Invalidate();
        _invalidateScreen = false;
    }

    private void StartFrame()
    {
        if (_isFrameInProgress)
        {
            return;
        }

        RzxRecorder?.NewFrame();
        KeySequencePlayer.NewFrame();

        if (RzxPlayer != null)
        {
            if (RzxPlayer.IsPlaybackActive)
            {
                Cpu.Clock.NewFrame(frameFetches: RzxPlayer.CurrentFrame?.FetchCounter ?? 0);
            }
        }
        else
        {
            Cpu.Clock.NewFrame(Clock.TicksPerFrame);
        }

        ScreenBuffer.NewFrame();
        AudioManager.NewFrame();
        Beta128.NewFrame(_ticksSinceReset);
    }

    private void EndFrame()
    {
        RzxRecorder?.EndFrame();

        _ticksSinceReset += Clock.UlaTicks;

        var audioBuffer = AudioManager.EndFrame();

        ScreenBuffer.EndFrame(Clock.UlaTicks);

        FrameCompleted?.Invoke(ScreenBuffer.FrameBuffer, audioBuffer);

        if (RzxPlayer?.IsPlaybackActive != true)
        {
            _timeMachine.AddEntry(this);
        }
        else
        {
            RzxPlayer.NextFrame();
        }
    }

    private void ToggleUlaPlus(bool value)
    {
        UlaPlus.IsEnabled = value;

        InvalidateUlaPlus();
    }

    private void InvalidateUlaPlus()
    {
        _invalidateScreen = true;

        ScreenBuffer.RefreshBorder(Clock.UlaTicks);
    }

    private bool DetectRomTrapSupport()
    {
        var (romBank0, romBank1) = Memory is Memory128K memory128K
            ? (memory128K.RomBank0, memory128K.RomBank1)
            : (Memory.OriginalRom, Memory.OriginalRom);

        _isRomTrapSupported[(int)RomBank.Bank0] = RomTraps.IsSupported(romBank0.Memory);
        _isRomTrapSupported[(int)RomBank.Bank1] = RomTraps.IsSupported(romBank1.Memory);

        return _isRomTrapSupported.Any(isSupported => isSupported);
    }

    private void BeforeInstruction(Word pc)
    {
        // A completed step stops before the next instruction, so its ROM trap runs only when execution continues
        if (_isStepping && IsStepComplete(pc))
        {
            return;
        }

        if (_hasRomTraps)
        {
            HandleRomTraps(pc);
        }
    }

    private void HandleRomTraps(Word pc)
    {
        // ROM traps only apply to the Spectrum ROM with the original tape routines,
        // not to a shadow ROM or another ROM bank paged in at the same address
        if (Memory.IsShadowRomActive || !_isRomTrapSupported[(int)Memory.RomBank])
        {
            return;
        }

        switch (pc)
        {
            case RomRoutines.LD_START:
                switch (TapeManager.TapeLoadSpeed)
                {
                    case TapeSpeed.Instant:
                        TapeManager.FastLoad();
                        break;

                    case TapeSpeed.Accelerated:
                        EmulationSpeed = MaxEmulationSpeed;
                        _isAcceleratedTapeSpeed = true;
                        break;
                }
                break;

            case RomRoutines.SA_BYTES:
                switch (TapeManager.TapeSaveSpeed)
                {
                    case TapeSpeed.Instant:
                        TapeManager.FastSave();
                        break;

                    case TapeSpeed.Accelerated:
                        EmulationSpeed = MaxEmulationSpeed;
                        _isAcceleratedTapeSpeed = true;
                        break;
                }

                break;

            case RomRoutines.LD_BYTES_RET:
            case RomRoutines.SA_BYTES_RET:
            case RomRoutines.ERROR_1:
                if (_isAcceleratedTapeSpeed)
                {
                    EmulationSpeed = 100;
                    _isAcceleratedTapeSpeed = false;
                }

                break;

            // case 0x1AF1:
            // case RomRoutines.SAVE_ETC:
            //     SnapshotManager.Save("2048.szx", this);
            //     break;
        }
    }

    private void RestartRzxRecorder()
    {
        if (RzxRecorder == null)
        {
            return;
        }

        lock (_frameLock)
        {
            RzxRecorder?.Restart();
        }
    }

    internal void AttachRzxRecorder(RzxRecorder recorder)
    {
        lock (_frameLock)
        {
            RzxRecorder = recorder;
            Bus.PortRead = recorder.PortRead;

            recorder.Attached();
        }
    }

    internal void DetachRzxRecorder(RzxRecorder recorder)
    {
        lock (_frameLock)
        {
            if (RzxRecorder != recorder)
            {
                return;
            }

            recorder.Detached();

            Bus.PortRead = null;
            RzxRecorder = null;
        }
    }
}