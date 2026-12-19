// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a pack of data alone does to the rules of a running world: it rewrites the formula one thing carries,
/// writes a modifier on a value no def of its own holds, and brings a thing whose effect the system of the
/// pack below it runs row by row (goal.md, "Data mod"). Nothing in the pack below, and no code at all, knows
/// this pack is there. The same world without it is in <see cref="SampleRulesTests"/>, which may not name a
/// mod.
/// </summary>
public class SampleDataModRulesTests
{
    // The stock each thing ends the tick with: the first thing's count as this pack patched it, and the
    // second thing's count with the one effect this pack brings added to it.
    private static readonly long[] TheStockWithTheModsEffect = [9, 7];

    /// <summary>The def this mod brings under its own name, which it then points a base thing at.</summary>
    private static readonly NamespacedId TheDefTheModBrings = new("sample.mod:thing-added");

    private static readonly NamespacedId TheDefTheModBringsForItsEffect = new("sample.mod:thing-gated");

    private static readonly Fixed64 Half = Fixed64.FromRaw(1L << 31);

    private static readonly Fixed64 OneAndAHalf = Fixed64.FromRaw(3L << 31);

    private static readonly Fixed64 ThreeQuarters = Fixed64.FromRaw(3L << 30);

    private static readonly Fixed64 OneAndThreeQuarters = Fixed64.FromRaw(7L << 30);

    private WorldHost _host = null!;

    private TableStore _things = null!;

    /// <summary>
    /// Where the mod's files are read from: it carries no code, so they are copied beside these tests rather
    /// than arriving through a project reference the way the pack it changes does.
    /// </summary>
    private static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    [OneTimeSetUp]
    public void RunTheRulesOfThePackWithTheModOverIt()
    {
        _host = SampleContent.HostOf(BasePack.Folder, Folder);
        var world = _host.Build([new SampleModule()]);
        world.Advance();
        _things = (TableStore)world.GetStore(SampleModule.Things);
    }

    [OneTimeTearDown]
    public void CloseTheWorld() => _host.Dispose();

    // The bug this catches: a formula a later pack patched being compiled from the file the pack below wrote,
    // so what a modder rewrote never runs.
    [Test]
    public void Advance_OfAWorldWithTheMod_EvaluatesTheFormulaTheModPatchedIn()
    {
        Assert.That(
            _things.Read<Fixed64>(SampleModule.OutputColumn).ToArray(),
            Is.EqualTo(new[] { (Half * Fixed64.FromRaw(3L << 32)) + DMath.Sqrt(Half), default(Fixed64) }),
            "three times the first thing's rate, where the pack below writes two");
    }

    // The bug this catches: modifiers being gathered from the def whose row they are on rather than from the
    // whole load, which would leave a modifier a mod writes on its own def reaching nothing.
    [Test]
    public void Advance_OfAWorldWithTheMod_CombinesTheModifierTheModWritesIntoEveryRow()
    {
        Assert.That(
            _things.Read<Fixed64>(SampleModule.AdjustedColumn).ToArray(),
            Is.EqualTo(new[] { ThreeQuarters, OneAndThreeQuarters }),
            "each thing's own rate with the quarter this mod adds to the value itself");
    }

    // The bug this catches: an effect's condition being decided once for the whole column instead of row by
    // row, which would add the mod's stock to the thing whose rate is below its gate as well.
    [Test]
    public void Advance_OfAWorldWithTheMod_AppliesTheModsEffectOnlyWhereItsConditionHolds()
    {
        Assert.That(_things.Read<long>(SampleModule.StockColumn).ToArray(), Is.EqualTo(TheStockWithTheModsEffect));
    }

    // The bug this catches: a mod reaching the values a module registered by changing the rows the module
    // filled from the defs, which would make the three readings above say nothing about the rules at all.
    [Test]
    public void Advance_OfAWorldWithTheMod_LeavesTheRateEveryThingsFileWrites()
    {
        Assert.That(
            _things.Read<Fixed64>(SampleModule.RateColumn).ToArray(), Is.EqualTo(new[] { Half, OneAndAHalf }));
    }

    // The bug this catches: a reference field a later pack patched being stocked from the file the pack below
    // wrote, so state that a modder pointed at a def of the mod's own would still name the base pack's.
    [Test]
    public void Advance_OfAWorldWithTheMod_StocksTheReferenceTheModPatchedOntoItsOwnDef()
    {
        Assert.That(
            _things.Read<ContentRef>(SampleModule.NeedsColumn).ToArray(),
            Is.EqualTo(new[]
            {
                SampleContent.ReferenceTo(_host.Defs, TheDefTheModBringsForItsEffect),
                SampleContent.ReferenceTo(_host.Defs, TheDefTheModBrings),
            }),
            "both things need a def only this mod holds, which the mod patched onto each of them");
    }
}
