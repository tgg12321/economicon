// SPDX-License-Identifier: AGPL-3.0-only

using TestMod.Presentation;

namespace Economicon.Cli.Tests;

/// <summary>
/// A frame of the mod's own, on a thread of its own: it takes whatever the mod's floor view is handed until
/// a publication of the tick it waits for arrives, keeps that one's cells and stops. It touches the mod's
/// presentation side and nothing else, so what it reads is what a renderer of the mod's floor would.
/// </summary>
internal sealed class FloorWatcher : IDisposable
{
    private readonly FloorView _view;
    private readonly long _from;
    private readonly Thread _thread;

    private bool _watching = true;
    private bool _took;

    private FloorWatcher(FloorView view, long from)
    {
        _view = view;
        _from = from;
        _thread = new Thread(this.TakeUntilItHasOne) { IsBackground = true, Name = "floor watcher" };
    }

    /// <summary>The tick of the publication it kept.</summary>
    internal long Tick { get; private set; }

    /// <summary>The tick whose warmth came with it as the previous values.</summary>
    internal long PreviousTick { get; private set; }

    /// <summary>The thread it read on, which is not the one the world advanced on.</summary>
    internal int ReadOnThread { get; private set; }

    /// <summary>The warmth of every cell as that tick left it.</summary>
    internal float[] Warmth { get; private set; } = [];

    /// <summary>The same cells as the tick before left them.</summary>
    internal float[] Previous { get; private set; } = [];

    /// <summary>Whether it has its publication yet, which the thread advancing the world reads while it watches.</summary>
    internal bool Took => Volatile.Read(ref _took);

    /// <summary>Starts a watcher of <paramref name="view"/> waiting for a publication of <paramref name="from"/> or later.</summary>
    internal static FloorWatcher Watching(FloorView view, long from)
    {
        var watcher = new FloorWatcher(view, from);
        watcher._thread.Start();
        return watcher;
    }

    public void Dispose()
    {
        Volatile.Write(ref _watching, false);
        _thread.Join();
    }

    /// <summary>
    /// Stops watching and waits for the thread, after which what it kept is the calling thread's to read:
    /// joining a thread is a full fence.
    /// </summary>
    /// <exception cref="InvalidOperationException">No publication of the tick it waited for ever reached it.</exception>
    internal void Stop()
    {
        this.Dispose();
        if (!_took)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"The mod's floor view was handed no publication of tick {_from} or later."));
        }
    }

    private void TakeUntilItHasOne()
    {
        this.ReadOnThread = Environment.CurrentManagedThreadId;
        while (Volatile.Read(ref _watching) && !_took)
        {
            if (!_view.Handover.TryTake(out var published))
            {
                continue;
            }

            if (published.Tick >= _from)
            {
                this.Tick = published.Tick;
                this.PreviousTick = published.PreviousTick;
                this.Warmth = WarmthOf(published.Rows);
                this.Previous = WarmthOf(published.Previous);
                Volatile.Write(ref _took, true);
            }

            _view.Handover.Release();
        }
    }

    // The cells copied out while the reader still holds them, which is all a frame would keep of a buffer
    // before giving it back.
    private static float[] WarmthOf(ReadOnlySpan<FloorCell> cells)
    {
        var warmth = new float[cells.Length];
        for (var cell = 0; cell < cells.Length; cell++)
        {
            warmth[cell] = cells[cell].Warmth;
        }

        return warmth;
    }
}
