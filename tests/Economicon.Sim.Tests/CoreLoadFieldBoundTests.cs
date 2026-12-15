// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The invariants <c>core-load</c> registers over its field store, each reading every row of the store's one
/// column and checking the bound every row keeps: the load the goal's speed scenario measures a check at
/// (goal.md, <c>Performance</c>). The module registers as many of them as whoever builds it asks for, and
/// none unless it is asked.
/// </summary>
public class CoreLoadFieldBoundTests
{
    // A size the fast tier runs in milliseconds, as the other core-load tests use: 160 entities over the
    // four archetypes, 16 removed and spawned a tick, a field store of 64 rows, and chunks of 16.
    private const int Entities = 160;
    private const int ChurnPerTick = 16;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;
    private const int Threads = 2;

    // Ticks of the filled world a check has to pass over: enough that the field pass has written every row
    // more than once.
    private const int CheckedTicks = 3;

    // Well over the bound, and over it after the field pass has halved it too: the fold leaves half of what
    // a row held plus a draw under one, so a row of ten is over five on the tick the check reads.
    private static readonly long RawOverTheBound = 10 * Fixed64.One.Raw;

    // And well under it: a row of minus ten is under minus four after the pass has halved it and added a
    // draw under one. The check reads a raw value unsigned, so a negative row is the other end of the one
    // comparison it makes.
    private static readonly long RawUnderTheBound = -RawOverTheBound;

    [Test]
    public void Build_AskedForTheScenariosFieldBounds_GivesAWorldCheckingOneUnderEachOfTheirIds()
    {
        var module = AModule(CoreLoadModule.ScenarioFieldBoundInvariants);
        using var host = AWorld(module);

        var world = host.World;

        Assert.Multiple(() =>
        {
            Assert.That(CoreLoadModule.ScenarioFieldBoundInvariants, Is.EqualTo(10));
            Assert.That(world.InvariantCount, Is.EqualTo(CoreLoadModule.ScenarioFieldBoundInvariants));
            Assert.That(
                RegisteredIds(world),
                Is.EqualTo(Enumerable
                    .Range(0, CoreLoadModule.ScenarioFieldBoundInvariants)
                    .Select(CoreLoadModule.FieldBoundId)
                    .ToArray()));
            Assert.That(RegisteredModules(world), Is.All.EqualTo(module.Id));
        });
    }

    [Test]
    public void Build_AskedForNoFieldBounds_GivesAWorldWithNoInvariantAtAll()
    {
        using var host = AWorld(AModule(bounds: 0));

        var world = host.World;

        Assert.That(world.InvariantCount, Is.Zero);
    }

    [Test]
    public void CoreLoadModule_AskedForFewerFieldBoundsThanNone_IsRefusedNamingTheCount()
    {
        var refused = Assert.Throws<ArgumentOutOfRangeException>(
            () => _ = new CoreLoadModule(Entities, ChurnPerTick, FieldRows) { FieldBoundInvariants = -1 });

        Assert.That(refused!.Message, Does.Contain("-1"));
    }

    [Test]
    public void Advance_WithEveryFieldRowInBounds_ChecksEveryTickAndReportsNothing()
    {
        var module = AModule(CoreLoadModule.ScenarioFieldBoundInvariants);
        using var host = AWorld(module);
        var world = host.Filled();

        for (var tick = 0; tick < CheckedTicks; tick++)
        {
            world.Advance();
        }

        Assert.Multiple(() =>
        {
            Assert.That(world.CheckInterval, Is.EqualTo(1));
            Assert.That(world.Tick, Is.EqualTo(module.FillTicks + CheckedTicks));
        });
    }

    // The bug this catches: an invariant that reads the wrong column, stops at the first row or compares the
    // wrong way round would report nothing here, and the speed scenario would then measure a check that
    // reads nothing. Both ends of the bound, because the check reads a raw value unsigned and makes one
    // comparison of the two: a row under zero and a row at or over two are the two sides of it.
    [TestCase(true)]
    [TestCase(false)]
    public void Advance_WithOneFieldRowOutsideItsBound_FailsEveryFieldBoundInvariantNamingTheRow(bool over)
    {
        var module = AModule(CoreLoadModule.ScenarioFieldBoundInvariants);

        // Checks on and the access check off, so the test can put a row over the bound between two ticks:
        // a world that checks store access lets no one but a declaring system write.
        using var host = AWorld(module, checksStoreAccess: false, checkInterval: 1);
        var world = host.Filled();
        var brokenRow = FieldRows - 1;
        ((TableStore)world.GetStore(CoreLoadModule.FieldId)).Write<Fixed64>(0)[brokenRow] =
            Fixed64.FromRaw(over ? RawOverTheBound : RawUnderTheBound);

        var failed = Assert.Throws<InvariantFailedException>(() => world.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(
                failed!.Failures.Select(failure => failure.Invariant),
                Is.EqualTo(Enumerable
                    .Range(0, CoreLoadModule.ScenarioFieldBoundInvariants)
                    .Select(CoreLoadModule.FieldBoundId)
                    .ToArray()));
            Assert.That(failed.Failures.Select(failure => failure.Module), Is.All.EqualTo(module.Id));
            var row = FormattableString.Invariant($"Row {brokenRow} ");
            Assert.That(failed.Failures, Is.All.Matches<InvariantFailure>(
                failure => failure.Message.Contains(row, StringComparison.Ordinal)));
        });
    }

    private static CoreLoadModule AModule(int bounds) =>
        new(Entities, ChurnPerTick, FieldRows) { FieldBoundInvariants = bounds };

    private static CoreLoadWorld AWorld(
        CoreLoadModule module, bool checksStoreAccess = true, int? checkInterval = null) =>
        new(module, Threads, ChunkSize, checksStoreAccess: checksStoreAccess, checkInterval: checkInterval);

    private static NamespacedId[] RegisteredIds(World world) =>
        [.. Enumerable.Range(0, world.InvariantCount).Select(order => world.GetInvariant(order).Id)];

    private static NamespacedId[] RegisteredModules(World world) =>
        [.. Enumerable.Range(0, world.InvariantCount).Select(order => world.GetInvariant(order).Module)];
}
