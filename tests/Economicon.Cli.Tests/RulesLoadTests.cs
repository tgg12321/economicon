// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>rules-load</c> scenario's tick: a compiled formula and a compiled condition evaluated for every row
/// of its table, and the fold of their results it leaves behind.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class RulesLoadTests
{
    // The tick these tests run: a table of a thousand rows, one evaluation of each rule a row. The tick's
    // shape - what it allocates, how it walks the table, what it folds - is the same at any size, and a
    // thousand rows are several calls of 256 with a last one that is not full. The scenario's own 100,000 are
    // pinned by EngineSuiteTests and run there in the slow tier.
    private const int Evaluations = 1_000;

    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void RunTick_OneTick_FoldsWhatTheTwoRulesWrittenInCSharpGiveForEveryRow()
    {
        var load = new RulesLoad(Evaluations);

        load.RunTick(tick: 0);

        Assert.That(load.Accumulated, Is.EqualTo(FoldOfEveryRow(Evaluations)));
    }

    // A tick starts at a row of its own (tick 1 at row 919 of these thousand), so it runs off the end of the
    // table and round to the start: every row is still evaluated once, and none twice.
    [Test]
    public void RunTick_ATickThatStartsPartWayThroughTheTable_StillFoldsEveryRowOnce()
    {
        var load = new RulesLoad(Evaluations);

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        Assert.That(load.Accumulated, Is.EqualTo(unchecked(2 * FoldOfEveryRow(Evaluations))));
    }

    [Test]
    public void Accumulated_BeforeAnyTick_IsZero()
    {
        var load = new RulesLoad(Evaluations);

        Assert.That(load.Accumulated, Is.Zero);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATickOfNoEvaluations_ThrowsNamingTheEvaluationsATickDoes(int evaluations)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new RulesLoad(evaluations));

        Assert.That(thrown.ParamName, Is.EqualTo("evaluationsPerTick"));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new RulesLoad(Evaluations);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The fold of all three ticks: proof the measured ticks really evaluated the rules.
        Assert.That(load.Accumulated, Is.EqualTo(unchecked(3 * FoldOfEveryRow(Evaluations))));
    }

    // The scenario's two rules written by hand over Fixed64's own operators and DMath, on a table drawn here
    // from the definition and not read from the load: the raw bits of the formula's result and 1 where the
    // condition holds, summed over every row. Nothing in either rule fails on this table.
    private static ulong FoldOfEveryRow(int rows)
    {
        var one = Fixed64.FromRaw(1L << 32);
        var half = Fixed64.FromRaw(1L << 31);
        var draws = new SplitMix64(seed: 1);
        ulong fold = 0;
        for (var row = 0; row < rows; row++)
        {
            var a = Fixed64.FromRaw((long)(draws.Next() >> 25));
            var b = Fixed64.FromRaw((long)(draws.Next() >> 32));
            var c = Fixed64.FromRaw((long)(draws.Next() >> 25));
            var d = Fixed64.FromRaw((long)(draws.Next() >> 32));
            var e = Fixed64.FromRaw((long)(draws.Next() >> 24));
            var f = Fixed64.FromRaw((long)draws.Next() >> 31);
            var m = (long)(draws.Next() % 1000);
            var n = (long)(draws.Next() % 1000) - 250;
            var closed = (draws.Next() & 1) != 0;

            var formula = DMath.Clamp((a * (one + b)) - (c * d), Fixed64.Zero, e) + DMath.Max(f, half);
            var condition = n > 0 && a < e && (!closed || m >= n);
            fold = unchecked(fold + (ulong)formula.Raw + (condition ? 1UL : 0UL));
        }

        return fold;
    }

    // SplitMix64, written out from its published steps: the stream the scenario's table is drawn from.
    private struct SplitMix64(ulong seed)
    {
        private ulong _state = seed;

        public ulong Next()
        {
            unchecked
            {
                _state += 0x9E37_79B9_7F4A_7C15;
                var mixed = _state;
                mixed = (mixed ^ (mixed >> 30)) * 0xBF58_476D_1CE4_E5B9;
                mixed = (mixed ^ (mixed >> 27)) * 0x94D0_49BB_1331_11EB;
                return mixed ^ (mixed >> 31);
            }
        }
    }
}
