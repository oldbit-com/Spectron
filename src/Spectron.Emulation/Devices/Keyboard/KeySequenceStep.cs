namespace OldBit.Spectron.Emulation.Devices.Keyboard;

/// <summary>
/// A single step of a key sequence: keys pressed and released together, or a pause when there are no keys.
/// </summary>
/// <param name="Keys">The keys to press together. Empty for a pause.</param>
/// <param name="PauseMilliseconds">The length of the pause. Not used when there are keys to press.</param>
public sealed record KeySequenceStep(IReadOnlyList<SpectrumKey> Keys, int PauseMilliseconds = 0)
{
    public bool IsPause => Keys.Count == 0;
}
