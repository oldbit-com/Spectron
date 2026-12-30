namespace OldBit.Spectron.Emulation.Devices.Keyboard;

/// <summary>
/// Progress of a key sequence.
/// </summary>
/// <param name="IsPlaying">True while the sequence is playing.</param>
/// <param name="Position">Number of steps started so far.</param>
/// <param name="Count">Total number of steps.</param>
public readonly record struct KeySequenceProgress(bool IsPlaying, int Position, int Count);
