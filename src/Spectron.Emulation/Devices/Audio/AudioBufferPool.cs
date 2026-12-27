namespace OldBit.Spectron.Emulation.Devices.Audio;

internal sealed class AudioBufferPool
{
    private readonly List<AudioBuffer> _pool = [];
    private int _position;

    internal AudioBufferPool(int capacity, int initialSize)
    {
        for (var i = 0; i < capacity; i++)
        {
            _pool.Add(new AudioBuffer(initialSize));
        }
    }

    /// <summary>
    /// Gets the current buffer, cleared. It stays the current one until <see cref="MoveNext"/> is called.
    /// </summary>
    internal AudioBuffer GetBuffer()
    {
        var buffer = _pool[_position];
        buffer.Clear();

        return buffer;
    }

    /// <summary>
    /// Moves to the next buffer. Call it only when the player has accepted the current one. Moving past rejected
    /// buffers would reach the ones still waiting to be played, and they would be overwritten.
    /// </summary>
    internal void MoveNext() => _position = (_position + 1) % _pool.Count;
}