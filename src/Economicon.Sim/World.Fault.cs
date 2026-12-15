// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a world does once a tick of it has failed: it remembers how, reads that out to anyone who asks, and
/// refuses every call that would run it on, because its stores hold what the failed tick wrote and nothing
/// short of a restore takes those writes back (design section 4.7).
/// </summary>
public sealed partial class World
{
    // The engine itself was running the tick when a step of it failed outside any system. Worked out on
    // each fault rather than held in a static field, which the determinism rule allows only for a constant or
    // a readonly number or string (SimStaticStateTests).
    private const string TickStepId = EnginePack + ":tick";

    private WorldFault? _fault;

    /// <summary>
    /// How this world broke, or <see langword="null"/> while every tick of it has finished: the tick that
    /// failed, the system or the step of the tick it failed in, and what was thrown there. A faulted world
    /// refuses to run on; restoring it from a save or a snapshot is the way back.
    /// </summary>
    public WorldFault? Fault => _fault;

    /// <summary>
    /// Records how the tick that is failing right now broke, as the first pass of the exception's own walk up
    /// the stack, which is why it is an exception filter rather than a catch block: the filter runs before the
    /// inner finally blocks, so the system that threw is still the running one. It always answers no, so the
    /// exception goes on to its host exactly as it was thrown, and a tick that finishes pays nothing for any
    /// of this.
    /// </summary>
    private bool TheFaultOf(long tick, Exception failure)
    {
        var running = _running;
        var step = new NamespacedId(TickStepId);
        _fault = running == NoSystem
            ? new WorldFault(tick, step, step, failure)
            : new WorldFault(tick, _schedule.IdAt(running), _schedule.ModuleAt(running), failure);

        return false;
    }

    // Costs a faulted world an exception and a healthy one one field check, which is the whole price the
    // tick pays for being refusable (work/m2-faulted-world/goal.md, Performance).
    private void RefuseAFaultedWorld(string call)
    {
        if (_fault is not null)
        {
            throw new WorldFaultedException(_fault, call);
        }
    }
}
