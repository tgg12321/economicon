// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The thread a text scene's heavy work runs on: rasterizing glyphs, expanding atlas pages into colours,
/// carrying them to the GPU and reading a font file, none of which may happen on the thread that draws the
/// frames (design section 4.2). The frame asks for a pass with <see cref="Wake"/> and does not wait for it,
/// so a frame costs what it draws and never what a glyph costs.
/// </summary>
/// <remarks>
/// A thread of its own and not the thread pool, for the same reason
/// <see cref="SnapshotWriteThread"/> is: the work is wanted for this one job for the life of the scene. One
/// thread asks for passes; <see cref="WaitForThePassAskedFor"/> waits for the pass that thread last asked
/// for, which setup uses to fill an atlas before the first frame is measured.
/// </remarks>
internal sealed class TextWorkThread : IDisposable
{
    private readonly Action _pass;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _asked = new(initialState: false);
    private readonly ManualResetEventSlim _idle = new(initialState: true);
    private bool _stopping;

    public TextWorkThread(Action pass)
    {
        _pass = pass;
        _thread = new Thread(RunPassesUntilStopped)
        {
            // A scene that forgets to dispose this must still be able to exit, as the job pool's workers are.
            IsBackground = true,
            Name = "Economicon glyph work",
        };
        _thread.Start();
    }

    /// <summary>
    /// What a pass threw, or nothing. A pass fails on this thread and not on the one that asked for it, so
    /// without this a run whose glyphs never reached the GPU would report that they had.
    /// </summary>
    public Exception? Failure { get; private set; }

    /// <summary>Asks for a pass and returns at once. Allocates nothing, so a frame may call it.</summary>
    public void Wake()
    {
        _idle.Reset();
        _asked.Set();
    }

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
                _asked.Wait();
                if (Volatile.Read(ref _stopping))
                {
                    return;
                }

                _asked.Reset();
                _pass();
                if (!_asked.IsSet)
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
