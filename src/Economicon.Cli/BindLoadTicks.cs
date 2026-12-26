// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The simulation's half of <c>bind-load</c>: the load's world ticked on the calling thread, either with the
/// view model subscribed to its rows or with nobody watching. The two run the same ticks and differ in the
/// publication alone, so the difference between them is what publishing the rows adds to a tick, which is the
/// number the goal's budget is stated on (work/m5-data-binding/goal.md, <c>Performance</c>). Apart from
/// <see cref="BindLoad"/>, whose ticks run on the simulation's own thread where a pass cannot time one.
/// </summary>
internal sealed class BindLoadTicks : IDisposable
{
    private readonly JsonLinesLog _log = new(Stream.Null, 0, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);
    private readonly JobScheduler _jobs = new(BindLoad.Workers);
    private readonly World _world;
    private readonly BindLoadView? _view;

    private long _taken;

    internal BindLoadTicks(int rows, int changedPerTick, bool watched)
    {
        var module = new BindLoadModule(rows, changedPerTick);
        _world = BindLoad.WorldOf(module, _log, _metrics, _jobs);
        if (watched)
        {
            _view = new BindLoadView(PublicationHandover<BindLoadRow>.MinimumBufferCount, rows);
            _view.Subscribe(_world);
        }
    }

    /// <summary>What a pass did, in one line, for whoever reads a report of it.</summary>
    internal string Produced => FormattableString.Invariant($"{_world.Tick} ticks, {_taken} publications taken");

    /// <summary>
    /// Takes the publication the last tick made and hands its buffer straight back, as a frame would, so the
    /// next tick publishes into a hand-over a reader keeps up with. Between ticks, so it is no tick's cost.
    /// </summary>
    internal void TakeThePublication()
    {
        if (_view is { } view && view.Handover.TryTake(out _))
        {
            view.Handover.Release();
            _taken++;
        }
    }

    /// <summary>One tick of the load, publishing its rows where they are watched.</summary>
    internal void RunTick() => _world.Advance();

    /// <summary>What the pass got wrong, each in one line, or nothing.</summary>
    internal IReadOnlyList<string> Faults()
    {
        if (_view is not { } view)
        {
            return [];
        }

        var faults = new List<string>();
        if (view.Handover.ReaderWaits + view.Handover.SimWaits != 0)
        {
            faults.Add("A tick or its reader waited for the other over the publication.");
        }

        // Every tick but the last, whose rows nobody is asked to take, was followed by a take.
        if (_taken != _world.Tick - 1)
        {
            faults.Add(FormattableString.Invariant(
                $"{_taken} publications were taken over {_world.Tick} ticks that each make one."));
        }

        return faults;
    }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }
}
