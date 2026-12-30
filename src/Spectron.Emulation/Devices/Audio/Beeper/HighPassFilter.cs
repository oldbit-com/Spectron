namespace OldBit.Spectron.Emulation.Devices.Audio.Beeper;

/// <summary>
/// Removes the constant (DC) part of the signal, so a level that is being held fades to silence. The ROM leaves
/// the MIC bit set after each key click. Without this filter, any gap in the playback, which the audio player fills
/// with silence, would be heard as a click.
/// </summary>
internal sealed class HighPassFilter
{
    private const double CutoffFreq = 20.0;

    private readonly float _decay;
    private float _lastInput;
    private float _lastOutput;

    public HighPassFilter(double statesPerSample, float clockFrequency)
    {
        var sampleRate = clockFrequency / statesPerSample;

        _decay = (float)Math.Exp(-2 * Math.PI * CutoffFreq / sampleRate);
    }

    internal void Apply(ref short sample)
    {
        var output = sample - _lastInput + _decay * _lastOutput;

        _lastInput = sample;
        _lastOutput = output;

        sample = (short)Math.Clamp(output, short.MinValue, short.MaxValue);
    }

    internal void Reset()
    {
        _lastInput = 0;
        _lastOutput = 0;
    }
}
