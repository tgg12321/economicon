// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a world does once a tick of it has failed: it remembers how, reads that out to anyone who asks, and
/// refuses every call that would run it on, because its stores hold what the failed tick wrote and nothing
/// short of a restore takes those writes back (design section 4.7).
/// <para>
/// Only the calls that would run it on are refused. Every read of a faulted world answers as it always did,
/// and what it shows is the partial state of the failed tick: what the tick wrote before a system of it
/// threw. That is the state a host looks at to see what broke, so the stores and their hashes,
/// <see cref="StateHashNow"/>, the schedule and the system times, the log, the metrics and the profiler, the
/// queued and refused commands, the tunables and the publications all go on being read, and
/// <see cref="Subscribe"/> and <see cref="Unsubscribe"/> go on being taken. A host that casts a store from
/// <see cref="GetStore(NamespacedId)"/> to its own type can still write its rows: the refusals are in front
/// of the engine's calls, not in front of every row of every store, which no tick could afford
/// (work/m2-faulted-world/goal.md, <em>Performance</em>).
/// </para>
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
        // The first fault is the one the world keeps. A step of the tick that names itself does so in a
        // filter of its own, inside this one, and the runtime runs the inner filter first.
        _fault ??= NewFault(tick, failure);

        return false;
    }

    /// <summary>
    /// Records a failure as the named step of the tick, for a step the engine itself runs outside any
    /// system: a filter of its own at the step's one call site, so a tick that finishes still pays nothing.
    /// </summary>
    private bool TheFaultOfTheStep(long tick, NamespacedId step, NamespacedId module, Exception failure)
    {
        _fault = new WorldFault(tick, step, module, failure);

        return false;
    }

    private WorldFault NewFault(long tick, Exception failure)
    {
        var running = _running;
        if (running != NoSystem)
        {
            return new WorldFault(tick, _schedule.IdAt(running), _schedule.ModuleAt(running), failure);
        }

        // An invariant is checked under no system, so where a broken rule came from is read off the failure
        // itself: the check put the invariant's own ID and module there when it raised it.
        if (WhatABrokenRuleNames(failure) is { } rule)
        {
            return new WorldFault(tick, rule.Source, rule.Module, failure);
        }

        var step = new NamespacedId(TickStepId);
        return new WorldFault(tick, step, step, failure);
    }

    private static (NamespacedId Source, NamespacedId Module)? WhatABrokenRuleNames(Exception failure) =>
        failure switch
        {
            InvariantThrewException threw => (threw.Invariant, threw.Module),
            InvariantFailedException { Failures: [var first, ..] } => (first.Source, first.Module),
            _ => null,
        };

    /// <summary>
    /// Throws this world's fault, naming <paramref name="refusedCall"/> as the call refused, if a tick of it
    /// has failed; does nothing while it is healthy. Every engine call a faulted world refuses begins with
    /// this, and so does the save path or the tick loop of a game or a mod built on the engine, so one
    /// faulted world is refused in the same words wherever it is reached.
    /// </summary>
    /// <param name="refusedCall">The name of the call being refused, as the message and
    /// <see cref="WorldFaultedException.RefusedCall"/> give it, for example <c>Advance</c>.</param>
    /// <exception cref="WorldFaultedException">A tick of this world failed.</exception>
    // Costs a faulted world an exception and a healthy one one field check, which is the whole price the
    // tick pays for being refusable (work/m2-faulted-world/goal.md, Performance).
    public void ThrowIfFaulted(string refusedCall)
    {
        if (_fault is not null)
        {
            throw new WorldFaultedException(_fault, refusedCall);
        }
    }
}
