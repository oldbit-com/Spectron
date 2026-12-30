namespace OldBit.Spectron.Emulation.Devices.Audio.AY;

/// <summary>
/// AY audion chip emulation.
/// Based on JSpeccy implementation: https://github.com/jsanchezv/JSpeccy/blob/master/src/main/java/machine/AY8912.java
/// </summary>
internal sealed class AyAudio
{
    private const int Multiplier = 100_000; // used to avoid floating point calculations and rounding errors
    private const int AyCycles = 16;
    private const int ClockStep = Multiplier * AyCycles;

    private readonly long _statesPerSample;
    private readonly double _sampleRate;

    private int _ayTicks;
    private int _frameStartTicks;
    private long _clockStepCounter;
    private readonly EmulatorClock _clock;
    private readonly AyDevice _ay;

    public AyAudio(EmulatorClock clock, AyDevice ay, double statesPerSample)
    {
        _clock = clock;
        _ay = ay;

        _statesPerSample = (long)(Multiplier * statesPerSample);
        _sampleRate = statesPerSample / AyCycles;

        _ay.OnUpdateAudio = () => Update(ElapsedTicks);
    }

    // The clock does not start the frame at zero when the previous one ran over. Those ticks have already been played.
    private int ElapsedTicks => _clock.UlaTicks - _frameStartTicks;

    internal void NewFrame()
    {
        _frameStartTicks = _clock.UlaTicks;

        _ay.ChannelA.Samples.Clear();
        _ay.ChannelB.Samples.Clear();
        _ay.ChannelC.Samples.Clear();
    }

    internal void EndFrame()
    {
        var frameTicks = ElapsedTicks;

        Update(frameTicks);
        _ayTicks -= frameTicks;
    }

    internal void Reset()
    {
        _frameStartTicks = 0;
        _ay.Reset();
    }

    private void Update(int ticks)
    {
        while (_ayTicks < ticks)
        {
            _ayTicks += 16;

            _ay.ChannelA.Update();
            _ay.ChannelB.Update();
            _ay.ChannelC.Update();
            _ay.Noise.Update();
            _ay.Envelope.Update();

            if (_ay.ChannelA.AmplitudeMode == AmplitudeMode.VariableLevel)
            {
                _ay.SetAmplitudeUsingEnvelope(_ay.ChannelA);
            }

            if (_ay.ChannelB.AmplitudeMode == AmplitudeMode.VariableLevel)
            {
                _ay.SetAmplitudeUsingEnvelope(_ay.ChannelB);
            }

            if (_ay.ChannelC.AmplitudeMode == AmplitudeMode.VariableLevel)
            {
                _ay.SetAmplitudeUsingEnvelope(_ay.ChannelC);
            }

            var remaining = _statesPerSample - _clockStepCounter;
            _clockStepCounter += ClockStep;

            if (remaining > ClockStep)
            {
                if ((_ay.ChannelA.Tone || _ay.ChannelA.ToneDisabled) && (_ay.Noise.Tone || _ay.ChannelA.NoiseDisabled))
                {
                    _ay.ChannelA.Volume += _ay.ChannelA.Amplitude;
                }

                if ((_ay.ChannelB.Tone || _ay.ChannelB.ToneDisabled) && (_ay.Noise.Tone || _ay.ChannelB.NoiseDisabled))
                {
                    _ay.ChannelB.Volume += _ay.ChannelB.Amplitude;
                }

                if ((_ay.ChannelC.Tone || _ay.ChannelC.ToneDisabled) && (_ay.Noise.Tone || _ay.ChannelC.NoiseDisabled))
                {
                    _ay.ChannelC.Volume += _ay.ChannelC.Amplitude;
                }
            }
            else
            {
                var percent = remaining / (double)ClockStep;

                // The step straddles the sample boundary: 'last' is the part that belongs to the current sample,
                // 'next' is the rest, carried over to the next sample (the whole step when 'last' rounds to 0).
                int lastA = 0, lastB = 0, lastC = 0;
                int nextA = 0, nextB = 0, nextC = 0;

                if ((_ay.ChannelA.Tone || _ay.ChannelA.ToneDisabled) && (_ay.Noise.Tone || _ay.ChannelA.NoiseDisabled))
                {
                    lastA = (int)(_ay.ChannelA.Amplitude * percent);
                    nextA = _ay.ChannelA.Amplitude - lastA;
                }

                if ((_ay.ChannelB.Tone || _ay.ChannelB.ToneDisabled) && (_ay.Noise.Tone || _ay.ChannelB.NoiseDisabled))
                {
                    lastB = (int)(_ay.ChannelB.Amplitude * percent);
                    nextB = _ay.ChannelB.Amplitude - lastB;
                }

                if ((_ay.ChannelC.Tone || _ay.ChannelC.ToneDisabled) && (_ay.Noise.Tone || _ay.ChannelC.NoiseDisabled))
                {
                    lastC = (int)(_ay.ChannelC.Amplitude * percent);
                    nextC = _ay.ChannelC.Amplitude - lastC;
                }

                _clockStepCounter -= _statesPerSample;

                _ay.ChannelA.Samples.Add((int)((_ay.ChannelA.Volume + lastA) / _sampleRate));
                _ay.ChannelB.Samples.Add((int)((_ay.ChannelB.Volume + lastB) / _sampleRate));
                _ay.ChannelC.Samples.Add((int)((_ay.ChannelC.Volume + lastC) / _sampleRate));

                _ay.ChannelA.Volume = nextA;
                _ay.ChannelB.Volume = nextB;
                _ay.ChannelC.Volume = nextC;
            }
        }
    }
}