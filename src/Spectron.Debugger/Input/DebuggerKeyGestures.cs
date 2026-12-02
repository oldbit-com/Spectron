using Avalonia.Input;

namespace OldBit.Spectron.Debugger.Input;

/// <summary>
/// Single source of truth for debugger keyboard shortcuts. Referenced from XAML
/// via <c>{x:Static input:DebuggerKeyGestures.Resume}</c>.
/// </summary>
public static class DebuggerKeyGestures
{
    // Cmd on macOS, Ctrl elsewhere
    private static KeyModifiers Command => OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    public static KeyGesture Pause { get; } = new(Key.F2);
    public static KeyGesture Resume { get; } = new(Key.F5);
    public static KeyGesture StepOver { get; } = new(Key.F10);
    public static KeyGesture StepInto { get; } = new(Key.F11);
    public static KeyGesture StepOut { get; } = new(Key.F11, KeyModifiers.Shift);

    public static KeyGesture CopyHex { get; } = new(Key.C, Command);
    public static KeyGesture CopyAscii { get; } = new(Key.C, Command | KeyModifiers.Shift);
}
