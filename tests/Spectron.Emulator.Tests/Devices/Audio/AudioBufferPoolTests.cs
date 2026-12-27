using OldBit.Spectron.Emulation.Devices.Audio;

namespace OldBit.Spectron.Emulator.Tests.Devices.Audio;

public class AudioBufferPoolTests
{
    [Fact]
    public void BufferPool_ShouldCreateNewBuffers()
    {
        var pool = new AudioBufferPool(4, 10);

        for (var i = 0; i < 4; i++)
        {
            pool.GetBuffer().Buffer.Length.ShouldBe(10);
            pool.GetBuffer().Count.ShouldBe(0);
            pool.MoveNext();
        }
    }

    [Fact]
    public void BufferPool_ShouldReturnBuffer()
    {
        var pool = new AudioBufferPool(4, 10);

        for (short i = 1; i <= 4; i++)
        {
            pool.GetBuffer().Add(i);
            pool.MoveNext();
        }

        for (var i = 1; i <= 5; i++)
        {
            pool.GetBuffer().Buffer[0].ShouldBe((byte)((i - 1) % 4 + 1));
            pool.MoveNext();
        }
    }

    [Fact]
    public void WhenBufferIsNotAccepted_ShouldReuseItAndKeepOthers()
    {
        var pool = new AudioBufferPool(4, 10);
        var queued = new List<AudioBuffer>();

        for (short i = 1; i <= 3; i++)
        {
            var buffer = pool.GetBuffer();
            buffer.Add(i);
            queued.Add(buffer);
            pool.MoveNext();
        }

        for (short i = 100; i < 110; i++)
        {
            pool.GetBuffer().Add(i);
        }

        queued.Select(buffer => buffer.Buffer[0]).ShouldBe([1, 2, 3]);
        queued.ShouldNotContain(pool.GetBuffer());
    }
}
