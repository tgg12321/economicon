// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Samples;

/// <summary>
/// The thread a sample program's heavy one-off work runs on: reading a font file, rasterizing the glyphs a frame
/// asked for and carrying atlas pages to the GPU, none of which may happen on the thread that draws (design
/// section 4.2). A frame asks for a pass with <see cref="Wake"/> and never waits for one, so a frame costs
/// what it draws. A game's own executable owns a thread like this; the engine hands out the work, not the
/// thread.
/// </summary>
/// <remarks>
/// Compiled into each sample program that draws text rather than shared as an assembly, the way the control
/// wiring under <c>src/DrivenHost</c> is: the two programs are compositions of their own and nothing outside
/// them consumes this, so one file linked by both is what keeps them from each writing it again.
/// </remarks>
internal sealed class GlyphWorkThread : IDisposable
{
    private readonly Action _pass;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _asked = new(initialState: false);
    private bool _stopping;

    public GlyphWorkThread(Action pass)
    {
        _pass = pass;
        _thread = new Thread(this.RunPassesUntilStopped)
        {
            // A run that fails before disposing this must still be able to exit.
            IsBackground = true,
            Name = "sample glyph work",
        };
        _thread.Start();
    }

    /// <summary>
    /// What a pass threw, or nothing. A pass fails here and not on the thread that asked for it, so without
    /// this a run whose glyphs never reached the GPU would look like one that simply drew none.
    /// </summary>
    public Exception? Failure { get; private set; }

    /// <summary>
    /// Runs <paramref name="work"/> on a thread of its own and waits for it. For work before the first frame,
    /// which the drawing thread may not do itself even though no frame is running yet.
    /// </summary>
    public static void Once(Action work)
    {
        var thread = new Thread(() => work()) { IsBackground = true, Name = "sample glyph work" };
        thread.Start();
        thread.Join();
    }

    /// <summary>Asks for a pass and returns at once. Allocates nothing, so a frame may call it.</summary>
    public void Wake() => _asked.Set();

    /// <summary>Ends the thread once the pass it is running finishes.</summary>
    public void Dispose()
    {
        _stopping = true;
        _asked.Set();
        _thread.Join();
        _asked.Dispose();
    }

    // The root of a thread, which is where whatever its work threw has to be caught: nothing above would see
    // it, and glyphs that never reached the GPU are a fact the run reports.
    private void RunPassesUntilStopped()
    {
        try
        {
            while (true)
            {
                _asked.Wait();
                if (Volatile.Read(ref _stopping))
                {
                    return;
                }

                _asked.Reset();
                _pass();
            }
        }
        catch (Exception failure)
        {
            this.Failure = failure;
        }
    }
}
