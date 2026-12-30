namespace OldBit.Spectron.Emulation.Devices.Keyboard;

/// <summary>
/// Presses and releases a sequence of keys, like a user typing on the Spectrum keyboard.
/// </summary>
/// <remarks>
/// Time is measured in emulated frames, not in real time, so keys always change between frames and the timing
/// is the same every time the sequence is played. It does not depend on the host, it follows the emulation speed
/// and it stops while the emulator is paused.
/// </remarks>
public sealed class KeySequencePlayer
{
    private const int FrameMilliseconds = 20;

    /// <summary>
    /// How long a key is held, 100 ms, which is typical for a person typing.
    /// </summary>
    internal const int HoldFrames = 5;

    /// <summary>
    /// The gap before the next key, 120 ms. The ROM needs 5 frames before it accepts the same key again.
    /// </summary>
    internal const int ReleaseFrames = 6;

    private readonly KeyboardState _keyboardState;
    private readonly Lock _lock = new();

    private IReadOnlyList<KeySequenceStep> _steps = [];
    private IReadOnlyList<SpectrumKey> _pressedKeys = [];
    private int _position;
    private int _framesLeft;
    private bool _isPlaying;

    /// <summary>
    /// Raised when playback starts, stops or moves to the next step. It can be raised on the emulator thread.
    /// </summary>
    public event Action? ProgressChanged;

    public KeySequenceProgress Progress
    {
        get
        {
            lock (_lock)
            {
                return new KeySequenceProgress(_isPlaying, _position, _steps.Count);
            }
        }
    }

    internal KeySequencePlayer(KeyboardState keyboardState) => _keyboardState = keyboardState;

    /// <summary>
    /// Starts playing the steps from the next frame. Replaces the sequence being played, if any.
    /// </summary>
    public void Start(IReadOnlyList<KeySequenceStep> steps)
    {
        lock (_lock)
        {
            ReleaseKeys();

            _steps = steps;
            _position = 0;
            _framesLeft = 0;
            _isPlaying = steps.Count > 0;
        }

        ProgressChanged?.Invoke();
    }

    /// <summary>
    /// Stops playing and releases the keys that are pressed.
    /// </summary>
    public void Stop()
    {
        lock (_lock)
        {
            if (!_isPlaying)
            {
                return;
            }

            ReleaseKeys();
            _isPlaying = false;
        }

        ProgressChanged?.Invoke();
    }

    internal void NewFrame()
    {
        lock (_lock)
        {
            if (!_isPlaying)
            {
                return;
            }

            if (_framesLeft > 1)
            {
                _framesLeft--;
                return;
            }

            if (_pressedKeys.Count > 0)
            {
                ReleaseKeys();
                _framesLeft = ReleaseFrames;

                return;
            }

            if (_position == _steps.Count)
            {
                _isPlaying = false;
            }
            else
            {
                NextStep();
            }
        }

        ProgressChanged?.Invoke();
    }

    private void NextStep()
    {
        var step = _steps[_position++];

        if (step.IsPause)
        {
            _framesLeft = ToFrames(step.PauseMilliseconds);
            return;
        }

        _pressedKeys = step.Keys;
        _keyboardState.KeyDown(_pressedKeys);
        _framesLeft = HoldFrames;
    }

    private void ReleaseKeys()
    {
        _keyboardState.KeyUp(_pressedKeys);
        _pressedKeys = [];
    }

    // Rounded up, so a pause is never shorter than requested
    private static int ToFrames(int milliseconds) => (milliseconds - 1) / FrameMilliseconds + 1;
}
