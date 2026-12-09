// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class WorldAllocationTests
{
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 10_000;

    // Enough systems to spread over all five phases with chains between them, and small enough that ten
    // thousand ticks of it run inside the fast tier's second.
    private const int Systems = 20;

    // Enough rules that a byte allocated per rule, rather than per check, shows up ten times over.
    private const int Invariants = 10;

    /// <summary>
    /// A byte allocated here is a byte every tick of every world allocates: a collection during play, which
    /// is the hitch the performance rule forbids. The tick's own work is what is on the count - the log's
    /// tick and system, the zone each system opens, the two clock readings that time it and the metric
    /// sample that closes the tick - because the systems themselves do nothing.
    /// </summary>
    [Test]
    public void Advance_AfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(timedTicks: 64);
        var world = host.Build([new ScheduleLoadModule(Systems)]);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every run advanced the world, and every tick ran every system.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(world.SystemCount, Is.EqualTo(Systems));
        Assert.That(host.Profiler.ZonesClosed, Is.EqualTo((long)(WarmUpRuns + MeasuredRuns) * Systems));
    }

    /// <summary>
    /// What a passing check costs a tick that checks every one of its rules: nothing. An invariant that finds
    /// nothing broken makes no call and composes no message, the context it is handed is a struct, and the
    /// list the check collects into is taken once when the world is built and cleared, never grown
    /// (work/m2-invariants-bundles/progress.md, T1).
    /// </summary>
    [Test]
    public void Advance_CheckingEveryRuleEveryTick_AllocatesNothing()
    {
        using var host = new WorldHost(timedTicks: 64, checkInterval: 1);
        var witnesses = new SameTickWitness[Invariants];
        var world = host.Build([new ScheduleLoadModule(Systems), .. WitnessedBy(witnesses)]);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick checked every rule, and every check found the rule kept.
        Assert.That(world.InvariantCount, Is.EqualTo(Invariants));
        Assert.That(world.SystemCount, Is.EqualTo(Systems + Invariants));
        Assert.That(witnesses[0].Checks, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(witnesses[^1].Checks, Is.EqualTo(WarmUpRuns + MeasuredRuns));
    }

    // Ten rules, each kept by a witness that is also a system of the tick: the system writes the tick and the
    // check reads it back, so each check really reads state and finds the rule kept.
    private static IReadOnlyList<IModule> WitnessedBy(SameTickWitness[] witnesses)
    {
        var systems = new SystemDeclaration[witnesses.Length];
        var invariants = new InvariantDeclaration[witnesses.Length];
        for (var i = 0; i < witnesses.Length; i++)
        {
            witnesses[i] = new SameTickWitness();
            var name = FormattableString.Invariant($"engine:rule{i}");
            systems[i] = new SystemDeclaration(new(name), SystemPhase.Update, witnesses[i]);
            invariants[i] = InvariantsModule.Invariant(name, witnesses[i]);
        }

        return [new SystemsModule("a:writes", systems), new InvariantsModule("b:rules", invariants)];
    }
}
