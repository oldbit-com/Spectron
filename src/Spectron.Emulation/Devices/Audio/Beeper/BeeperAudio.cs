namespace OldBit.Spectron.Emulation.Devices.Audio.Beeper;

internal sealed class BeeperAudio
{
    private const int AccuracyMultiplier = 1000;  // Used to avoid floating point arithmetic and rounding errors

    private byte _lastEarMic;
    private int _sampleTicks;   // Ticks collected so far for the current sample (multiplied)
    private long _sampleSum;    // Sum of the levels over those ticks
    private int _frameStartTicks;

    private readonly EmulatorClock _clock;
    private readonly int _statesPerSample;
    private readonly BeeperStates _beeperStates = new();
    private readonly LowPassFilter _lowPassFilter;
    private readonly HighPassFilter _highPassFilter;

    private const int Volume = 10_000;
    private readonly short[] _volumeLevels =
    [
        0,         // -Volume,
        (short)(0.66f / 3.70f * Volume),
        -(short)(3.56f / 3.70f * Volume),
        -Volume
    ];

    internal AudioSamples Samples { get; } = new();

    internal BeeperAudio(EmulatorClock clock, double statesPerSample, float clockMhz)
    {
        _clock = clock;
        _statesPerSample = (int)(AccuracyMultiplier * statesPerSample);

        _lowPassFilter = new LowPassFilter(statesPerSample, clockMhz * 1_000_000);
        _highPassFilter = new HighPassFilter(statesPerSample, clockMhz * 1_000_000);
    }

    // The last instruction usually runs past the end of the frame, so the clock does not start the next one at zero.
    // Those ticks have already been played.
    private int ElapsedTicks => _clock.UlaTicks - _frameStartTicks;

    internal void NewFrame()
    {
        _frameStartTicks = _clock.UlaTicks;
        Samples.Clear();

        // Anything left is from a frame that was not played, e.g. when the audio is muted
        _beeperStates.Reset();
    }

    internal void EndFrame()
    {
        var startTicks = 0;

        for (var i = 0; i < _beeperStates.Count; i++)
        {
            var state = _beeperStates[i];

            AddLevel(state.EarMic, state.Ticks - startTicks);
            startTicks = state.Ticks;
        }

        AddLevel(_lastEarMic, ElapsedTicks - startTicks);

        _beeperStates.Reset();
    }

    internal void Update(byte value)
    {
        var earMic = (value >> 3) & 0x03;

        if (_lastEarMic != earMic)
        {
            _beeperStates.Add(ElapsedTicks, _lastEarMic);
        }

        _lastEarMic = (byte)earMic;
    }

    internal void Reset()
    {
        _beeperStates.Reset();
        _sampleTicks = 0;
        _sampleSum = 0;
        _frameStartTicks = 0;
        _lastEarMic = 0;
        _lowPassFilter.Reset();
        _highPassFilter.Reset();
    }

    /// <summary>
    /// Adds the level held for the given number of ticks. Each sample is the average level over its duration. The output
    /// can change several times within a sample, and taking just one of those levels would add tones that are not there.
    /// </summary>
    private void AddLevel(byte earMic, int ticks)
    {
        long level = _volumeLevels[earMic];
        var duration = ticks * AccuracyMultiplier;

        while (_sampleTicks + duration >= _statesPerSample)
        {
            var missingTicks = _statesPerSample - _sampleTicks;

            AddSample((short)((_sampleSum + level * missingTicks) / _statesPerSample));

            duration -= missingTicks;
            _sampleTicks = 0;
            _sampleSum = 0;
        }

        // The rest belongs to the next sample
        _sampleTicks += duration;
        _sampleSum += level * duration;
    }

    private void AddSample(short sample)
    {
        // Make edges smoother
        _lowPassFilter.Apply(ref sample);

        // Remove the constant level, so it is silent when the output does not change
        _highPassFilter.Apply(ref sample);

        Samples.Add(sample);
    }
}
