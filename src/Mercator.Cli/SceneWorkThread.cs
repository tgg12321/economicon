// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Cli;

/// <summary>
/// The thread a scene's heavy work runs on: rasterizing glyphs, expanding atlas pages into colours, carrying
/// them to the GPU, reading a font file, writing a record for every cell of a planet, none of which may
/// happen on the thread that draws the frames (design section 4.2). The frame asks for a pass with
/// <see cref="Wake"/> and does not wait for it, so a frame costs what it draws and never what a glyph or a
/// cell costs.
/// </summary>
/// <remarks>
/// A thread of its own and not the thread pool, for the same reason
/// <see cref="SnapshotWriteThread"/> is: the work is wanted for this one job for the life of the scene. One
/// thread asks for passes; <see cref="WaitForThePassAskedFor"/> waits for the pass that thread last asked
/// for, which setup uses to fill an atlas before the first frame is measured.
/// </remarks>
internal sealed class SceneWorkThread : IDisposable
{
    /// <summary>What the thread of a scene rasterizing and uploading glyphs is called.</summary>
    public const string GlyphWork = "Mercator glyph work";

    // A kernel event and not a ManualResetEventSlim, because this thread's own waiting is on the count the
    // scenes' allocation tests read: the slim event spins before it blocks and creates its lock object the
    // first time a wait has to block for real, which is 24 bytes on this thread at whatever moment the PC is
    // first busy enough to lose the spin - inside a measured frame as readily as before one. The renderer's
    // upload thread waits on a kernel event for the same reason (TextureUploads).
    private readonly AutoResetEvent _asked = new(initialState: false);
    private readonly ManualResetEventSlim _idle = new(initialState: true);
    private readonly Action _pass;
    private readonly Thread _thread;
    private bool _stopping;
    private bool _wanted;
    private long _bytesAllocated;

    public SceneWorkThread(string name, Action pass)
    {
        _pass = pass;
        _thread = new Thread(RunPassesUntilStopped)
        {
            // A scene that forgets to dispose this must still be able to exit, as the job pool's workers are.
            IsBackground = true,
            Name = name,
        };
        _thread.Start();
    }

    /// <summary>
    /// What a pass threw, or nothing. A pass fails on this thread and not on the one that asked for it, so
    /// without this a run whose glyphs never reached the GPU would report that they had.
    /// </summary>
    public Exception? Failure { get; private set; }

    /// <summary>
    /// The bytes the passes of this thread have allocated, up to the end of the last one that finished. A
    /// thread's count can be read by that thread alone, so the thread keeps it for whoever measures a frame:
    /// a scene that rasterized a glyph on the frame thread instead would otherwise leave this at nothing.
    /// </summary>
    public long BytesAllocated => Volatile.Read(ref _bytesAllocated);

    /// <summary>Asks for a pass and returns at once. Allocates nothing, so a frame may call it.</summary>
    public void Wake()
    {
        _idle.Reset();
        Volatile.Write(ref _wanted, true);
        _asked.Set();
    }

    /// <summary>
    /// Whether the pass last asked for has finished, read without waiting for it: what a frame asks when it
    /// wants the work only if it is ready, as the planet's frame does before it hands a set of records over
    /// (<see cref="PlanetLoad"/>). Allocates nothing.
    /// </summary>
    public bool PassFinished => _idle.IsSet;

    /// <summary>Waits until the pass asked for has run. For setup, never for a frame.</summary>
    public void WaitForThePassAskedFor() => _idle.Wait();

    /// <summary>Ends the thread once the pass it is running finishes.</summary>
    public void Dispose()
    {
        _stopping = true;
        _asked.Set();
        _thread.Join();
        _asked.Dispose();
        _idle.Dispose();
    }

    // The root of a thread, which is where a host catches what its work threw: nothing above would see it,
    // and glyphs that never reached the GPU are a fact the run has to report.
    private void RunPassesUntilStopped()
    {
        try
        {
            while (true)
            {
                _asked.WaitOne();
                if (Volatile.Read(ref _stopping))
                {
                    return;
                }

                // Cleared before the pass, so a wake that arrives while it runs leaves the thread wanted and
                // the pass after it is not reported idle. An auto-reset event has taken its own signal here,
                // and a wake during the pass puts it back, so that pass runs without waiting.
                Volatile.Write(ref _wanted, false);
                _pass();
                Volatile.Write(ref _bytesAllocated, GC.GetAllocatedBytesForCurrentThread());
                if (!Volatile.Read(ref _wanted))
                {
                    _idle.Set();
                }
            }
        }
        catch (Exception failure)
        {
            Failure = failure;
            _idle.Set();
        }
    }
}
