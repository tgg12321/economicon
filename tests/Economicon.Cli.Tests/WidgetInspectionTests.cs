// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What the stand-in mod does with the engine's job scheduler (testmods/TestMod): an ordered reduction with a
/// combine of its own and chunk streams keyed by its own system ID, on a scheduler it is handed, all reached
/// through Economicon.Core's public API alone, as a mod reaches them.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class WidgetInspectionTests
{
    // 40 benches of widgets, the last one the 16 left over.
    private const int Widgets = 10_000;
    private const int WidgetsPerBench = 256;

    // The mod's own numbers, restated here: the reference below is written from what the mod says it does
    // and not read off its loop.
    private const long Grades = 100;
    private const long RejectedBelow = 7;

    private static readonly WorldSeed Seed = new(1);

    // A system the engine itself declares, named as the engine's jobs-load scenario names its own
    // (JobsLoad): what the mod's draws are compared against.
    private static readonly NamespacedId AnEngineSystem = new("engine:jobs-load");

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 2;
    private const int MeasuredTicks = 5;

    [Test]
    public void Inspector_TheSystemTheModDrawsUnder_IsAnIdInTheModsOwnPack()
    {
        Assert.That(WidgetInspection.Inspector.ToString(), Is.EqualTo("testmod:inspection"));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    public void Inspect_OnAnyNumberOfThreads_LeavesTheBacklogOneThreadCarriesBenchToBench(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var inspection = new WidgetInspection(Seed, scheduler, Widgets, WidgetsPerBench);

        var backlog = inspection.Inspect(tick: 0);

        Assert.Multiple(() =>
        {
            Assert.That(backlog, Is.EqualTo(BacklogCarriedByOneThread(WidgetInspection.Inspector, tick: 0)));

            // The mod's draws are its own: the same world, benches and tick under an engine system's ID
            // reject other widgets, so adding the mod changes no engine system's draws.
            Assert.That(backlog, Is.Not.EqualTo(BacklogCarriedByOneThread(AnEngineSystem, tick: 0)));
        });
    }

    [Test]
    public void Inspect_ASecondTick_DrawsThatTicksOwnNumbersAndNotTheFirstsAgain()
    {
        using var scheduler = new JobScheduler(threadCount: 2);
        var inspection = new WidgetInspection(Seed, scheduler, Widgets, WidgetsPerBench);
        var first = inspection.Inspect(tick: 0);

        var second = inspection.Inspect(tick: 1);

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.EqualTo(BacklogCarriedByOneThread(WidgetInspection.Inspector, tick: 1)));
            Assert.That(second, Is.Not.EqualTo(first));
        });
    }

    [TestCase(0, WidgetsPerBench, "widgets")]
    [TestCase(Widgets, 0, "widgetsPerBench")]
    public void Constructor_AnInspectionOfNoWidgetsOrBenches_ThrowsNamingWhichItWas(
        int widgets, int widgetsPerBench, string named)
    {
        using var scheduler = new JobScheduler(threadCount: 1);

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => new WidgetInspection(Seed, scheduler, widgets, widgetsPerBench));

        Assert.That(thrown.ParamName, Is.EqualTo(named));
    }

    // On one thread the caller's count is every byte the inspection allocated; what the scheduler does on
    // its workers is the engine's own test (JobSchedulerAllocationTests).
    [Test]
    public void Inspect_AfterWarmUp_AllocatesNothing()
    {
        using var scheduler = new JobScheduler(threadCount: 1);
        var inspection = new WidgetInspection(Seed, scheduler, Widgets, WidgetsPerBench);
        var backlogs = 0L;

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => backlogs += inspection.Inspect(tick));

        Assert.That(allocated, Is.Zero);

        // The backlogs of all seven ticks: proof the measured calls really ran.
        Assert.That(backlogs, Is.Not.Zero);
    }

    // The backlog one thread leaves by hand, with no scheduler: each bench counts the widgets its own stream
    // grades below the mark, and what the benches before it left is halved before its own rejects are added,
    // so the order of the benches is part of the answer.
    private static long BacklogCarriedByOneThread(NamespacedId system, long tick)
    {
        var backlog = 0L;
        for (int bench = 0, first = 0; first < Widgets; bench++, first += WidgetsPerBench)
        {
            var grades = RandomSource.ForChunk(Seed, system, bench, tick);
            var rejected = 0L;
            for (var widget = first; widget < int.Min(Widgets, first + WidgetsPerBench); widget++)
            {
                rejected += grades.NextLong(0, Grades) < RejectedBelow ? 1 : 0;
            }

            backlog = (backlog / 2) + rejected;
        }

        return backlog;
    }
}
