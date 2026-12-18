// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>modifier-load</c> scenario's tick: the eight modifiers its pack carries for one registered value,
/// combined onto the base of every row of its table, and the fold of the results it leaves behind.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class ModifierLoadTests
{
    // The tick these tests run: a table of a thousand rows, one combining of a row's eight modifiers. The
    // tick's shape - what it allocates, how it walks the table, what it folds - is the same at any size, and
    // a thousand rows are several calls of 256 with a last one that is not full. The scenario's own 100,000
    // are pinned by EngineSuiteTests and run there in the slow tier.
    private const int Values = 1_000;

    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    private static readonly Fixed64 One = Fixed64.FromRaw(1L << 32);
    private static readonly Fixed64 Half = Fixed64.FromRaw(1L << 31);

    private string _folder = string.Empty;

    [SetUp]
    public void NameAFolderOfItsOwn() =>
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-bench-modifier-load-tests-{Guid.NewGuid():N}");

    [TearDown]
    public void RemoveTheFolder()
    {
        // The folder this test named and wrote, under the machine's temporary folder, and nothing else
        // (CLAUDE.md, on deleting files).
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // The shape the budget is set on, as goal.md names it: eight modifiers on one value, four of each kind,
    // the adds taken before the multiplies whatever order the def file wrote them in.
    [Test]
    public void Constructor_ThePackItLoads_CarriesTheEightModifiersTheBudgetIsSetOn()
    {
        var load = new ModifierLoad(Values, _folder);

        Assert.Multiple(() =>
        {
            Assert.That(load.Modifiers.InOrder, Has.Length.EqualTo(ModifierLoad.ModifiersPerValue));
            Assert.That(load.Modifiers.Adds, Is.EqualTo(ModifierLoad.ModifiersPerValue / 2));
            Assert.That(load.Modifiers.Value.Name, Is.EqualTo(ModifierLoadPack.Rate));
        });
    }

    [Test]
    public void RunTick_OneTick_FoldsWhatTheModifiersWrittenInCSharpGiveForEveryRow()
    {
        var load = new ModifierLoad(Values, _folder);

        load.RunTick(tick: 0);

        Assert.That(load.Accumulated, Is.EqualTo(FoldOfEveryRow(Values)));
    }

    // A tick starts at a row of its own (tick 1 at row 919 of these thousand), so it runs off the end of the
    // table and round to the start: every row is still combined once, and none twice.
    [Test]
    public void RunTick_ATickThatStartsPartWayThroughTheTable_StillFoldsEveryRowOnce()
    {
        var load = new ModifierLoad(Values, _folder);

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        Assert.That(load.Accumulated, Is.EqualTo(unchecked(2 * FoldOfEveryRow(Values))));
    }

    [Test]
    public void Accumulated_BeforeAnyTick_IsZero()
    {
        var load = new ModifierLoad(Values, _folder);

        Assert.That(load.Accumulated, Is.Zero);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATickOfNoValues_ThrowsNamingTheValuesATickCombines(int values)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new ModifierLoad(values, _folder));

        Assert.That(thrown.ParamName, Is.EqualTo("valuesPerTick"));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new ModifierLoad(Values, _folder);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The fold of all three ticks: proof the measured ticks really combined the modifiers.
        Assert.That(load.Accumulated, Is.EqualTo(unchecked(3 * FoldOfEveryRow(Values))));
    }

    // The scenario's eight modifiers written by hand over Fixed64's own operators, on a table drawn here from
    // the definition and not read from the load: the base of every row with its four adds and then its four
    // multiplies, in the order the load documents, summed over every row. No row fails.
    private static ulong FoldOfEveryRow(int rows)
    {
        var draws = new SplitMix64(seed: 1);
        ulong fold = 0;
        for (var row = 0; row < rows; row++)
        {
            var rate = Fixed64.FromRaw((long)(draws.Next() >> 26));
            var flat = Fixed64.FromRaw((long)(draws.Next() >> 32));
            var share = Fixed64.FromRaw((long)(draws.Next() >> 32));
            var step = Fixed64.FromRaw((long)(draws.Next() >> 32));
            var bonus = Fixed64.FromRaw((long)(draws.Next() >> 32));
            var scaleA = Scale(ref draws);
            var scaleB = Scale(ref draws);
            var scaleC = Scale(ref draws);
            var boost = Fixed64.FromRaw((long)(draws.Next() >> 34));

            var added = rate + flat + (share * Half) + step + (bonus * Half);
            var combined = added * scaleA * (One + boost) * scaleB * scaleC;
            fold = unchecked(fold + (ulong)combined.Raw);
        }

        return fold;
    }

    private static Fixed64 Scale(ref SplitMix64 draws) =>
        Fixed64.FromRaw((3L << 30) + (long)(draws.Next() >> 33));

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
