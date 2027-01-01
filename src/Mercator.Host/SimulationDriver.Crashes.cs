// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Mercator.Core.Jobs;
using Mercator.Reports;

namespace Mercator.Host;

/// <summary>
/// What the simulation thread does with a failure of its own. It does not end the process where it stands:
/// the frame thread owns the window and the device, so the fault is kept and thrown on the next frame, which
/// is where it reaches a thread's top and a crash guard writes the report. Two things have to happen first,
/// before the frame runs again: the world is known to have broken, so that a save written in between is not
/// recorded as a way back, and the failure is marked with the thread it came from, so that the report names
/// the simulation and not the frame that found it.
/// </summary>
internal sealed partial class SimulationDriver
{
    // The guard a run installed, or none. A host given none keeps the fault for the frame exactly as it did
    // before crash reports existed.
    private readonly CrashGuard? _guard;

    private void TheWorldBroke(Exception cause)
    {
        // Before the fault is published: the frame may write a save between the break and its next look at
        // the fault, and a save of a world that has broken is no way back (goal.md).
        _guard?.WorldFaulted();
        ThreadAFailureCameFrom.Was(cause, KindOf(cause));
        Volatile.Write(ref _fault, cause);
        _settled.Set();
    }

    // A chunk that threw on a worker is thrown again on the thread that ran the parallel call, which here is
    // the simulation's own: the worker is the thread the report must name.
    private static EngineThread KindOf(Exception cause) =>
        JobScheduler.ThreadOfTheFailingChunk(cause) > 0 ? EngineThread.JobWorker : EngineThread.Simulation;

    // The fault as the frame is given it: the tick it broke on, and the same mark, so that the report names
    // the thread the failure came from however many hands it passed through.
    private InvalidOperationException TheFaultAsTheFrameSeesIt(Exception fault)
    {
        var seen = new InvalidOperationException(
            string.Create(CultureInfo.InvariantCulture, $"Simulation failed at tick {Tick}."), fault);
        if (ThreadAFailureCameFrom.Of(fault) is { } kind)
        {
            ThreadAFailureCameFrom.Was(seen, kind);
        }

        return seen;
    }
}
