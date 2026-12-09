// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What the stand-in mod does with the engine's repeatable randomness and its entity IDs
/// (testmods/TestMod): an ID in its own pack, a stream keyed by that ID, and an entity ID allocator of its
/// own, all reached through Economicon.Core's public API alone, as a mod reaches them.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class WidgetSamplingTests
{
    // The world the mod samples in. Which seed it is changes nothing the mod does - a draw costs the same
    // from any seed - and fixing it is what makes the numbers below the same on every machine.
    private static readonly WorldSeed Seed = new(1);

    // What one tick of WidgetsPerTick widgets batches and passes, and what two ticks do. All four were
    // computed by a reference written from squares64's listing, T1's fold, T6's bounded draw, T7's fraction,
    // the money rule's rounding and T10's ID layout rather than read off the mod's loop
    // (tmp/t16/reference.py, work/m1-rng-ids/progress.md, T16), and are the same on every machine: every
    // step is 64-bit integer arithmetic.
    private const long BatchedByTheFirstTick = 49_276;
    private const long PassedByTheFirstTick = 24_811;
    private const long BatchedByTheFirstTwoTicks = 100_248;
    private const long PassedByTheFirstTwoTicks = 50_031;

    // The 64 bits the mod's sampling system draws for the first widget of the first tick - slot 0 on its
    // first use - and the bits an engine system draws from the same seed, entity and tick. Both from the
    // same reference: the system's ID is the only part of the key that differs.
    private const ulong WhatTheModDraws = 0xF39D09B90EA327A1;
    private const ulong WhatAnEngineSystemDraws = 0x1E17030A32991F2F;

    // A system the engine itself declares, named as the engine's rng-draws scenario names its own
    // (RngDrawsLoad): what the mod's draws are compared against.
    private static readonly NamespacedId AnEngineSystem = new("engine:rng-draws");

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void Sampler_TheSystemTheModDrawsUnder_IsAnIdInTheModsOwnPack()
    {
        Assert.Multiple(() =>
        {
            Assert.That(WidgetSampling.Sampler.Pack, Is.EqualTo("testmod"));
            Assert.That(WidgetSampling.Sampler.Name, Is.EqualTo("sampling"));
            Assert.That(WidgetSampling.Sampler.ToString(), Is.EqualTo("testmod:sampling"));
        });
    }

    [Test]
    public void RunTick_OneTick_BatchesAndPassesWhatEveryWidgetsOwnStreamDrew()
    {
        var sampling = new WidgetSampling(Seed);

        sampling.RunTick(tick: 0);

        Assert.Multiple(() =>
        {
            Assert.That(sampling.Batched, Is.EqualTo(BatchedByTheFirstTick));
            Assert.That(sampling.Passed, Is.EqualTo(PassedByTheFirstTick));
        });
    }

    [Test]
    public void RunTick_ASecondTick_DrawsThatTicksOwnNumbersAndNotTheFirstsAgain()
    {
        var sampling = new WidgetSampling(Seed);

        sampling.RunTick(tick: 0);
        sampling.RunTick(tick: 1);

        Assert.Multiple(() =>
        {
            Assert.That(sampling.Batched, Is.EqualTo(BatchedByTheFirstTwoTicks));
            Assert.That(sampling.Passed, Is.EqualTo(PassedByTheFirstTwoTicks));

            // A loop that keyed its streams by neither its tick nor its IDs' reuse counters would draw the
            // first tick's numbers twice.
            Assert.That(sampling.Batched, Is.Not.EqualTo(2 * BatchedByTheFirstTick));
        });
    }

    [Test]
    public void RunTick_OneTick_TakesItsWidgetsFromItsOwnAllocatorAndGivesThemBack()
    {
        var sampling = new WidgetSampling(Seed);

        sampling.RunTick(tick: 0);

        Assert.Multiple(() =>
        {
            // The tick's widgets are gone by the end of it, so the next tick costs what this one did.
            Assert.That(sampling.LiveCount, Is.Zero);

            // The first widget of a world's first tick is the first slot on its first use.
            Assert.That(sampling.Widgets[0].ToString(), Is.EqualTo("0#1"));
            Assert.That(sampling.Widgets.Length, Is.EqualTo(WidgetSampling.WidgetsPerTick));
        });
    }

    [Test]
    public void RunTick_ASecondTick_SamplesWidgetsWhoseSlotsCameBackWithFurtherCounters()
    {
        var sampling = new WidgetSampling(Seed);

        sampling.RunTick(tick: 0);
        sampling.RunTick(tick: 1);

        // The allocator hands a freed slot out again most-recently-freed first, two counters on: the first
        // tick removed its widgets in order, so the second tick's first widget is the last slot of the first
        // tick, on its second use (work/m1-rng-ids/progress.md, T10).
        Assert.That(
            sampling.Widgets[0].ToString(),
            Is.EqualTo($"{WidgetSampling.WidgetsPerTick - 1}#3"));
    }

    [Test]
    public void Sampler_OnTheSameSeedEntityAndTick_DrawsOtherNumbersThanAnEngineSystem()
    {
        var sampling = new WidgetSampling(Seed);
        sampling.RunTick(tick: 0);
        var widget = sampling.Widgets[0];

        var mine = RandomSource.ForEntity(Seed, WidgetSampling.Sampler, widget, tick: 0).NextBits();
        var theEngines = RandomSource.ForEntity(Seed, AnEngineSystem, widget, tick: 0).NextBits();

        Assert.Multiple(() =>
        {
            Assert.That(mine, Is.EqualTo(WhatTheModDraws));
            Assert.That(theEngines, Is.EqualTo(WhatAnEngineSystemDraws));

            // A mod's system draws its own numbers: the same world, the same widget and the same tick under
            // another system's ID are other numbers, so adding the mod changes no engine system's draws.
            Assert.That(mine, Is.Not.EqualTo(theEngines));
        });
    }

    [Test]
    public void Batched_BeforeAnyTick_IsZero()
    {
        var sampling = new WidgetSampling(Seed);

        Assert.Multiple(() =>
        {
            Assert.That(sampling.Batched, Is.Zero);
            Assert.That(sampling.Passed, Is.Zero);
            Assert.That(sampling.LiveCount, Is.Zero);
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATickOfNoWidgets_ThrowsNamingTheWidgetsATickSamples(int widgets)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new WidgetSampling(Seed, widgets));

        Assert.That(thrown.ParamName, Is.EqualTo("widgetsPerTick"));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var sampling = new WidgetSampling(Seed);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated. The
        // allocator and the array of the tick's widgets are made in the constructor, which is setup and not
        // a tick, and the allocator's own storage grows to its bound in the warm-up tick.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => sampling.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // What the three ticks batched: proof the measured loop really ran and was not elided.
        Assert.That(sampling.Batched, Is.Not.Zero);
    }
}
