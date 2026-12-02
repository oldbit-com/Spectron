using System;
using Avalonia.Input;

namespace OldBit.Spectron.Input;

/// <summary>
/// Single source of truth for application keyboard shortcuts. Referenced from XAML
/// via <c>{x:Static input:KeyGestures.LoadFile}</c> and from code (e.g. native menu).
/// </summary>
public static class KeyGestures
{
    private static bool IsMacOS => OperatingSystem.IsMacOS();

    // Cmd on macOS, Ctrl elsewhere
    private static KeyModifiers Command => IsMacOS ? KeyModifiers.Meta : KeyModifiers.Control;

    // File
    public static KeyGesture LoadFile { get; } = new(Key.O, Command);
    public static KeyGesture BrowseGames { get; } = new(Key.O, Command | KeyModifiers.Shift);
    public static KeyGesture SaveFile { get; } = new(Key.S, Command);
    public static KeyGesture QuickSave { get; } = new(Key.F5);
    public static KeyGesture QuickLoad { get; } = new(Key.F6);
    public static KeyGesture Settings { get; } = IsMacOS ? new(Key.OemComma, KeyModifiers.Meta) : new(Key.E, KeyModifiers.Control);
    public static KeyGesture Exit { get; } = IsMacOS ? new(Key.Q, KeyModifiers.Meta) : new(Key.F4, KeyModifiers.Control);

    // Control
    public static KeyGesture Pause { get; } = new(Key.F2);
    public static KeyGesture TimeMachine { get; } = new(Key.F3);
    public static KeyGesture Nmi { get; } = new(Key.F12, KeyModifiers.Control);
    public static KeyGesture Reset { get; } = new(Key.F3, KeyModifiers.Control);
    public static KeyGesture HardReset { get; } = new(Key.F3, KeyModifiers.Control | KeyModifiers.Shift);

    // Tools
    public static KeyGesture TakeScreenshot { get; } = new(Key.C, Command);
    public static KeyGesture ViewScreenshots { get; } = new(Key.S, Command | KeyModifiers.Shift);

    // View
    public static KeyGesture FullScreen { get; } = new(Key.Enter, KeyModifiers.Shift | KeyModifiers.Alt);

    // Tape & Disk
    public static KeyGesture InsertTape { get; } = new(Key.T, Command);
    public static KeyGesture InsertDiskA { get; } = new(Key.D, Command);

    // Debug & Help
    public static KeyGesture Debugger { get; } = new(Key.F11);
    public static KeyGesture KeyboardHelp { get; } = new(Key.F1);

    // Editing (Favourites)
    public static KeyGesture Delete { get; } = IsMacOS ? new(Key.Back, KeyModifiers.Meta) : new(Key.Delete);
    public static KeyGesture Cut { get; } = new(Key.X, Command);
    public static KeyGesture Copy { get; } = new(Key.C, Command);
    public static KeyGesture Paste { get; } = new(Key.V, Command);
    public static KeyGesture MoveUp { get; } = new(Key.Up, Command);
    public static KeyGesture MoveDown { get; } = new(Key.Down, Command);
}
