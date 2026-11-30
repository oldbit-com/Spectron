using OldBit.Spectron.Emulation.Files;
using OldBit.Spectron.Emulation.Snapshot;
using OldBit.Spectron.Files.Rzx;
using OldBit.Spectron.Files.Rzx.Blocks;

namespace OldBit.Spectron.Emulation.Rzx;

/// <summary>
/// Records emulator input into an in-memory RZX file.
/// </summary>
/// <remarks>
/// An RZX frame is the number of opcode fetches (R register increments, INTA excluded) and the port read
/// values between two interrupts. Playback runs the fetches of a frame and then triggers INT, so a frame
/// must end exactly where the interrupt was accepted:
/// <list type="bullet">
/// <item>The emulator frame end is where INT is signalled, so it is a pending frame boundary.</item>
/// <item>If the CPU accepts the interrupt, usually straight away, but also later in the interrupt window
/// after EI, the frame ends at that point, including the few fetches made before it.</item>
/// <item>If the interrupt is not accepted (DI), the frame ends at the pending boundary. Playback will then
/// trigger an INT that is ignored, just like it was ignored during the recording.</item>
/// </list>
/// Events that change the machine state without port reads (ROM traps, NMI, reset) cannot be replayed,
/// so a new snapshot is inserted after them.
/// </remarks>
public sealed class RzxRecorder(Emulator emulator, SnapshotManager snapshotManager, string fileName)
{
    private readonly List<byte> _inValues = [];
    private SnapshotBlock? _currentSnapshot;

    // Fetch counts are running totals since the recording started. Clock.FrameFetches is reset on every
    // emulator frame, so the total is the fetches of the completed emulator frames plus the current ones.
    private long _completedFramesFetches;
    private long _rzxFrameStartFetches;

    private FrameBoundary? _pendingBoundary;

    private readonly RzxFile _recording = new()
    {
        Creator = new CreatorBlock
        {
            CreatorName = "Spectron",
            MajorVersion = 1,
            MinorVersion = 2,
        }
    };

    public string FileName => fileName;

    public bool IsRecording { get; private set; }

    private long TotalFetches => _completedFramesFetches + emulator.Cpu.Clock.FrameFetches;

    private FrameBoundary CurrentBoundary => new(TotalFetches, _inValues.Count);

    /// <summary>
    /// Starts recording. Safe to call while the emulator is running, the recording starts between frames.
    /// </summary>
    public void Start()
    {
        if (IsRecording)
        {
            return;
        }

        emulator.AttachRzxRecorder(this);
    }

    /// <summary>
    /// Stops recording and returns the recording.
    /// </summary>
    public RzxFile Stop()
    {
        if (IsRecording)
        {
            emulator.DetachRzxRecorder(this);
        }

        return _recording;
    }

    internal void Attached()
    {
        IsRecording = true;

        _completedFramesFetches = 0;
        _pendingBoundary = null;

        AddSnapshot();
    }

    internal void Detached()
    {
        WriteFrameAtPendingBoundary();
        TryWriteRzxFrame(CurrentBoundary);

        if (_currentSnapshot?.Recording.Frames.Count == 0)
        {
            _recording.Snapshots.Remove(_currentSnapshot);
        }

        IsRecording = false;
    }

    internal void NewFrame() => _completedFramesFetches += emulator.Cpu.Clock.FrameFetches;

    internal void EndFrame()
    {
        // A boundary carried over from the previous frame means its interrupt was ignored.
        WriteFrameAtPendingBoundary();

        _pendingBoundary = CurrentBoundary;
    }

    internal void InterruptAccepted()
    {
        _pendingBoundary = null;

        var frameWritten = TryWriteRzxFrame(CurrentBoundary);

        if (!frameWritten && _currentSnapshot?.Recording.Frames.Count == 0)
        {
            // The interrupt was accepted straight after the snapshot was taken. Playback starts with
            // instructions, not an interrupt, so the snapshot must include the interrupt.
            AddSnapshot();
        }
    }

    /// <summary>
    /// When unsupported event is encountered, the recorder needs to restart with new snapshot.
    /// </summary>
    internal void Restart()
    {
        _pendingBoundary = null;

        TryWriteRzxFrame(CurrentBoundary);
        AddSnapshot();
    }

    internal void PortRead(byte value) => _inValues.Add(value);

    private void WriteFrameAtPendingBoundary()
    {
        if (_pendingBoundary is not { } boundary)
        {
            return;
        }

        TryWriteRzxFrame(boundary);
        _pendingBoundary = null;
    }

    private bool TryWriteRzxFrame(FrameBoundary boundary)
    {
        var fetches = boundary.TotalFetches - _rzxFrameStartFetches;

        if (fetches <= 0)
        {
            return false;
        }

        var frame = new RecordingFrame { FetchCounter = (Word)Math.Min(fetches, Word.MaxValue) };
        frame.InValues.AddRange(_inValues.GetRange(0, boundary.PortReadCount));

        _inValues.RemoveRange(0, boundary.PortReadCount);
        _currentSnapshot?.Recording.Frames.Add(frame);
        _rzxFrameStartFetches = boundary.TotalFetches;

        return true;
    }

    private void AddSnapshot()
    {
        // Replace the current snapshot if no frames were recorded since it was taken
        if (_currentSnapshot?.Recording.Frames.Count == 0)
        {
            _recording.Snapshots.Remove(_currentSnapshot);
        }

        using var stream = new MemoryStream();
        snapshotManager.Save(stream, FileType.Szx, emulator);

        _currentSnapshot = new SnapshotBlock("szx", stream.ToArray());
        _recording.Snapshots.Add(_currentSnapshot);

        _rzxFrameStartFetches = TotalFetches;
        _inValues.Clear();
    }

    private readonly record struct FrameBoundary(long TotalFetches, int PortReadCount);
}
