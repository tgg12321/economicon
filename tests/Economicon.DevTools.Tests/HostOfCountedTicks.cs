// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;

namespace Economicon.DevTools.Tests;

/// <summary>
/// A game host with no window, as large as the tools' own panel so that every widget of theirs is laid out
/// where the pointer can reach it, and a run of nothing but ticks: every advance is taken, so the tick the
/// host publishes is the number of advances its own schedule asked for and nothing a world decided. Paired with
/// <see cref="HeldClock"/>, no tick runs unasked, so the tick a control answers is the one the host's own
/// speed and step controls left the run at.
/// </summary>
internal static class HostOfCountedTicks
{
    /// <summary>A started host over <paramref name="clock"/>, which the caller disposes.</summary>
    /// <param name="log">Where the host writes.</param>
    /// <param name="clock">The clock its schedule is paced by.</param>
    /// <param name="whatATickCosts">
    /// How long one advance holds the simulation thread, spun out on a real clock rather than slept away: a
    /// control queued while a tick of that length is in flight is answered no sooner than its end, which is
    /// what a test of the frame thread's own cost needs (work/m5-devtools-console/plan.json, T11). Nothing by
    /// default, which is a run of free ticks.
    /// </param>
    /// <param name="mayEnd">
    /// What a tick waits for before it ends, so a test can keep one in flight for as long as it looks at the
    /// frame thread without a busy simulation thread taking the frame's own core; the caller disposes it after
    /// the host. A tick gives up on it after five seconds.
    /// </param>
    internal static GameHost Started(
        JsonLinesLog log, TimeProvider clock, TimeSpan whatATickCosts = default, ManualResetEventSlim? mayEnd = null)
    {
        var host = new GameHost(
            log,
            new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame),
            ToolsOverTheControlApi.PanelWidth,
            ToolsOverTheControlApi.PanelHeight);
        try
        {
            var ticks = new CountedTicks(whatATickCosts, mayEnd);
            host.StartSimulation(
                1, 4, 1,
                _ => new SessionPort(ticks.Advance, static (_, _, _) => 0, () => ticks.Tick, static () => 0ul),
                clock);
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    private sealed class CountedTicks(TimeSpan whatATickCosts, ManualResetEventSlim? mayEnd)
    {
        private long _tick;

        internal long Tick => Volatile.Read(ref _tick);

        internal bool Advance()
        {
            var started = Stopwatch.GetTimestamp();
            while (Stopwatch.GetElapsedTime(started) < whatATickCosts)
            {
                // Spun and not slept: a sleep is rounded up to the system's own timer and would make a tick
                // cost whatever that is rather than what the test asked for.
            }

            _ = mayEnd?.Wait(5_000);
            Interlocked.Increment(ref _tick);
            return true;
        }
    }
}
