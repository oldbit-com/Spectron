using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;
using OldBit.Spectron.Emulation.Commands;
using OldBit.Spectron.Emulation.Devices.Gamepad;
using OldBit.Spectron.Emulation.Devices.Joystick;
using OldBit.Spectron.Emulation.Devices.Mouse;
using OldBit.Spectron.Input;
using OldBit.Spectron.Models;
using OldBit.Spectron.Settings;

namespace OldBit.Spectron.ViewModels;

partial class MainViewModel
{
    private void HandleKeyDown(KeyEventArgs e)
    {
        if (MainWindow?.IsActive != true)
        {
            return;
        }

        _keyboardHandler.KeyPressed(e);

        switch (e)
        {
            case { Key: Key.Escape }:
                if (IsPaused)
                {
                    HandleTogglePause();
                }
                else if (IsMenuVisible && WindowState == Avalonia.Controls.WindowState.FullScreen)
                {
                    IsMenuVisible = false;
                }
                break;

            case { Key: Key.F10, KeyModifiers: KeyModifiers.None } when WindowState == Avalonia.Controls.WindowState.FullScreen:
                IsMenuVisible = !IsNativeMenuEnabled;
                MainMenu?.Focus();
                e.Handled = true;
                return;

            case { Key: Key.F5, KeyModifiers: KeyModifiers.Control }:
                HandleMachineReset(hardReset: true);
                return;
        }
    }

    private void HandleKeyUp(KeyEventArgs e)
    {
        if (MainWindow?.IsActive != true)
        {
            return;
        }

        _keyboardHandler.KeyReleased(e);
    }

    private void HandleSpectrumKeyPressed(object? sender, SpectrumKeyEventArgs e)
    {
        if (MainWindow?.IsActive != true && !e.IsSimulated)
        {
            return;
        }

        if (JoystickHandled(e))
        {
            return;
        }

        Emulator?.KeyboardState.KeyDown(e.Keys);
    }

    private void HandleSpectrumKeyReleased(object? sender, SpectrumKeyEventArgs e)
    {
        if (MainWindow?.IsActive != true && !e.IsSimulated || IsPaused)
        {
            return;
        }

        if (JoystickHandled(e))
        {
            return;
        }

        Emulator?.KeyboardState.KeyUp(e.Keys);
    }

    /// <summary>
    /// The emulator is usually paused at this point, because opening the key sequence window deactivates the main window.
    /// </summary>
    private void HandleKeySequenceStarted()
    {
        MainWindow?.Activate();

        _shouldResume = false;

        if (IsPaused)
        {
            Resume();
        }
    }

    private void ConfigureShiftKeys(KeyboardSettings settings) => _keyboardHandler.UpdateSettings(settings);

    private bool JoystickHandled(SpectrumKeyEventArgs e)
    {
        if (!IsKeyboardJoystickEmulationEnabled)
        {
            return false;
        }

        var joystickInput = KeyboardHandler.ToJoystickAction(e.Key, _preferences.Joystick.FireKey);

        if (joystickInput == JoystickInput.None)
        {
            return false;
        }

        if (e.IsKeyPressed)
        {
            Emulator?.JoystickManager.Pressed(joystickInput);
        }
        else
        {
            Emulator?.JoystickManager.Released(joystickInput);
        }

        return true;
    }

    private void CommandManagerOnCommandReceived(object? sender, CommandEventArgs e)
    {
        if (e.Command is not GamepadActionCommand gamepadCommand)
        {
            return;
        }

        if (gamepadCommand.State == InputState.Pressed)
        {
            return;
        }

        if (MainWindow?.IsActive != true)
        {
            return;
        }

        switch (gamepadCommand.Action)
        {
            case GamepadAction.Pause:
                HandleTogglePause();
                break;

            case GamepadAction.Rewind:
                Dispatcher.UIThread.InvokeAsync(async () => await OpenTimeMachineWindow());
                break;

            case GamepadAction.QuickSave:
                HandleQuickSave();
                break;

            case GamepadAction.QuickLoad:
                HandleQuickLoad();
                break;

            case GamepadAction.NMI:
                Emulator?.RequestNmi();
                break;
        }
    }

    partial void OnJoystickTypeChanged(JoystickType value)
    {
        StatusBarViewModel.JoystickType = value;
        Emulator?.JoystickManager.Configure(value);
    }

    partial void OnMouseTypeChanged(MouseType value)
    {
        StatusBarViewModel.IsMouseEnabled = value != MouseType.None;

        ConfigureMouseCursor();

        if (Emulator == null)
        {
            return;
        }

        Emulator.MouseManager.Configure(value);
        _mouseInputHandler = new MouseInputHandler(Emulator.MouseManager);
    }

    private bool IsKeyboardJoystickEmulationEnabled =>
        JoystickType != JoystickType.None && _preferences.Joystick.EmulateUsingKeyboard;

    public void HandleMouseMoved(Point position, Rect bounds) =>
        _mouseInputHandler?.MouseMoved(BorderSize, position, bounds);

    public void HandleMouseButtonStateChanged(PointerPoint point, Rect bounds) =>
        _mouseInputHandler?.ButtonsStateChanged(point);

    private void ConfigureMouseCursor() => MouseCursor = MouseType != MouseType.None && _preferences.Mouse.IsStandardMousePointerHidden
        ? MouseCursors.None
        : MouseCursors.Default;
}