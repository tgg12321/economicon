// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Sim;
using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A def type a mod brings gets inheritance and all four operations, with nothing asked of the mod beyond
/// the one registry call it already makes: a pack inherits from, patches, replaces and removes
/// <c>testmod:</c> defs, and a fault of each kind the resolving stage reports is told about the mod's def
/// type exactly as it is told about the engine's own sample one - the same kind, the same stage, the same
/// pack, file and line (goal.md, "A mod can use it").
/// </summary>
public class TestModResolvingTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int ContentFaults = 1;

    private const string Defs = "defs/one.json";

    private static readonly DefTypeUnderTest Mod = DefTypeUnderTest.Mod;

    private static readonly DefTypeUnderTest Sample = DefTypeUnderTest.Sample;

    /// <summary>A chain longer than any def may inherit through, so one def of it is past the limit.</summary>
    private const int ChainTooLong = 20;

    /// <summary>Every fault kind the resolving stage reports, with where the seeded set is faulted.</summary>
    private static readonly (string Seed, string Kind, string Pack, int Line)[] EveryResolvingFault =
    [
        ("a parent no pack declares", "missing-parent", "base", 2),
        ("a parent circle", "parent-cycle", "base", 2),
        ("a parent chain past the limit", "parent-chain-too-long", "base", 19),
        ("a patch of a def no pack declares", "operation-on-missing-def", "mod", 2),
        ("an add of an id an earlier pack declared", "def-id-already-declared", "mod", 2),
    ];

    private static readonly long[] TheTrailOfTheParent = [1, 2];

    [Test]
    public void Load_ADefOfTheModsTypeThatNamesAParent_HasTheFieldsItLeavesOutFromTheDefAboveIt()
    {
        var heir = (WidgetDef)Resolved("testmod:widget-heir").Value;

        Assert.Multiple(() =>
        {
            Assert.That(heir.Name, Is.EqualTo("its own"));
            Assert.That(heir.Price, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "its parent's half");
            Assert.That(heir.Sold, Is.True, "its parent's");
            Assert.That(heir.Trail, Is.EqualTo(TheTrailOfTheParent), "its parent's");
            Assert.That(heir.Grade.Limit, Is.EqualTo(4), "its parent's, nested record and all");
        });
    }

    [Test]
    public void Load_ADefOfTheModsTypeAPatchNames_HasThePatchedFieldAndKeepsTheRest()
    {
        var patched = Resolved(Mod.DefId.ToString());

        Assert.Multiple(() =>
        {
            Assert.That(((WidgetDef)patched.Value).Batch, Is.EqualTo(42), "the patching pack's");
            Assert.That(((WidgetDef)patched.Value).Name, Is.EqualTo("one"), "the pack that declared it");
            Assert.That(patched.WhereOf(Mod.Whole)?.Pack, Is.EqualTo("mod"));
            Assert.That(patched.WhereOf(Mod.Words)?.Pack, Is.EqualTo("base"));
        });
    }

    // Inheritance is resolved once every pack has had its say (questions.md, A4), for a def type a mod
    // brought as much as for the engine's own.
    [Test]
    public void Load_ADefOfTheModsTypeInheritingFromAPatchedDef_HasThePatchedValue()
    {
        var heir = Resolved("testmod:widget-heir");

        Assert.Multiple(() =>
        {
            Assert.That(((WidgetDef)heir.Value).Batch, Is.EqualTo(42));
            Assert.That(heir.WhereOf(Mod.Whole)?.Pack, Is.EqualTo("mod"), "the patch's place, not its parent's");
        });
    }

    [Test]
    public void Load_ADefOfTheModsTypeAReplaceNames_IsTheReplacingPacksDefWhole()
    {
        var replaced = Resolved("testmod:widget-swap");

        Assert.Multiple(() =>
        {
            Assert.That(((WidgetDef)replaced.Value).Note, Is.Null, "the declaring pack's note is not kept");
            Assert.That(replaced.Where.Pack, Is.EqualTo("mod"));
            Assert.That(replaced.WhereOf(Mod.Whole)?.Pack, Is.EqualTo("mod"));
        });
    }

    [Test]
    public void Load_ADefOfTheModsTypeARemoveNames_IsNotInTheResult()
    {
        var load = Loaded();

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.That(
            load.Defs.Select(def => def.Id.ToString()), Has.None.EqualTo("testmod:widget-gone"));
    }

    // The point of the item: a modder's mistake about what a def inherits or what a pack does to a def is
    // reported exactly as the same mistake about the engine's own sample def type. The two pack sets are
    // written from one description, entry for entry on the same lines, so a difference between the two
    // reports is a difference in how the two def types are treated and nothing else.
    [TestCaseSource(nameof(EveryResolvingFault))]
    public void ContentValidate_AResolvingFaultAboutTheModsDefType_IsReportedAsTheSameFaultAboutTheSamplesIs(
        (string Seed, string Kind, string Pack, int Line) fault)
    {
        var inTheMod = OnlyFaultOf(Mod, fault.Seed);
        var inTheSample = OnlyFaultOf(Sample, fault.Seed);

        Assert.Multiple(() =>
        {
            Assert.That(inTheMod.Fault.Kind, Is.EqualTo(fault.Kind));
            Assert.That(inTheMod.Fault.Kind, Is.EqualTo(inTheSample.Fault.Kind));
            Assert.That(inTheMod.Fault.Stage, Is.EqualTo("resolving"));
            Assert.That(inTheMod.Fault.Stage, Is.EqualTo(inTheSample.Fault.Stage));
            Assert.That(inTheMod.Fault.Pack, Is.EqualTo(fault.Pack));
            Assert.That(inTheMod.Fault.Pack, Is.EqualTo(inTheSample.Fault.Pack));
            Assert.That(inTheMod.Fault.Path, Is.EqualTo(Defs));
            Assert.That(inTheMod.Fault.Path, Is.EqualTo(inTheSample.Fault.Path));
            Assert.That(inTheMod.Fault.Line, Is.EqualTo(fault.Line));
            Assert.That(inTheMod.Fault.Line, Is.EqualTo(inTheSample.Fault.Line));
            Assert.That(
                Mod.ByRole(inTheMod.Fault.WhatTheColumnPointsAt(inTheMod.File)),
                Is.EqualTo(Sample.ByRole(inTheSample.Fault.WhatTheColumnPointsAt(inTheSample.File))),
                "the column itself moves with the length of a name; what it lands on may not");
            Assert.That(
                Mod.ByRole(inTheMod.Fault.Message),
                Is.EqualTo(Sample.ByRole(inTheSample.Fault.Message)),
                "the same sentence about either def type, its own names in it");
            Assert.That(inTheMod.Fault.Ids, Has.Length.EqualTo(inTheSample.Fault.Ids.Length));
            Assert.That(
                NamesIn(inTheMod.Fault.Ids), Is.All.StartWith("testmod:"), "the mod's own names and no other");
            Assert.That(NamesIn(inTheSample.Fault.Ids), Is.All.StartWith("sample:"));
        });
    }

    /// <summary>The IDs a fault names, without the words among them that are no ID (an operation's name).</summary>
    private static string[] NamesIn(string[] ids) =>
        [.. ids.Where(id => id.Contains(':', StringComparison.Ordinal))];

    /// <summary>
    /// The pack set the operations and the inheritance are read off: a pack that declares four defs of the
    /// mod's def type, one of them inheriting from another, and a pack that patches one, replaces one and
    /// removes one.
    /// </summary>
    private static ContentLoad Loaded()
    {
        using var folder = PackFolder.Create();
        var basePack = folder.Pack("base", PackFolder.Manifest("base"), (Defs, DefTypeUnderTest.FileOf(
            Mod.DefOf(Mod.DefId.ToString()),
            Mod.ChildOf("testmod:widget-heir", Mod.DefId.ToString()),
            Mod.DefOf("testmod:widget-swap", $", \"{Mod.Optional}\": \"written where the def was declared\""),
            Mod.DefOf("testmod:widget-gone"))));
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base"), (Defs,
            DefTypeUnderTest.FileOf(
                Mod.OperationOn("patch", Mod.DefId.ToString()),
                Mod.OperationOn("replace", "testmod:widget-swap"),
                Mod.OperationOn("remove", "testmod:widget-gone"))));
        using var packs = PackSet.Open([basePack, mod]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(each => each.ToString())));
        return ContentLoad.Of(packs, Registered(), new RuleValueCatalogue([]));
    }

    private static BoundDef Resolved(string id)
    {
        var load = Loaded();
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var found = load.Defs.SingleOrDefault(
            def => string.Equals(def.Id.ToString(), id, StringComparison.Ordinal));
        Assert.That(found, Is.Not.Null, $"no def called '{id}' was bound");
        return found!;
    }

    /// <summary>
    /// The one fault a seeded pack set gives, read out of the verb's own JSON, with the text of the file it
    /// was found in, so what its column points at can be compared between the two def types.
    /// </summary>
    private static (ReportedFault Fault, string File) OnlyFaultOf(DefTypeUnderTest type, string seed)
    {
        using var folder = PackFolder.Create();

        var run = Validate(Seeded(folder, type, seed));

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
        Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
        var fault = ReportedFault.Of(errors.GetProperty("shown")[0]);
        return (fault, System.IO.File.ReadAllText(Path.Combine(folder.PathOf(fault.Pack), fault.Path)));
    }

    /// <summary>
    /// The pack set one fault is seeded on, with nothing else wrong with it, written for whichever def type
    /// is handed in. Every pack is called the same and every file sits at the same path, so the two def
    /// types' reports differ in nothing a test does not compare.
    /// </summary>
    private static string[] Seeded(PackFolder folder, DefTypeUnderTest type, string seed) => seed switch
    {
        "a parent no pack declares" =>
        [
            Pack(folder, "base", DefTypeUnderTest.FileOf(
                type.DefOf(type.DefId.ToString(), DefTypeUnderTest.Inheriting(type.Nobody)))),
        ],
        "a parent circle" =>
        [
            Pack(folder, "base", DefTypeUnderTest.FileOf(
                type.DefOf(type.DefId.ToString(), DefTypeUnderTest.Inheriting(type.OtherId.ToString())),
                type.DefOf(type.OtherId.ToString(), DefTypeUnderTest.Inheriting(type.DefId.ToString())))),
        ],
        "a parent chain past the limit" =>
            [Pack(folder, "base", DefTypeUnderTest.FileOf(type.Chain(ChainTooLong)))],
        "a patch of a def no pack declares" =>
        [
            Pack(folder, "base", DefTypeUnderTest.FileOf(type.DefOf(type.DefId.ToString()))),
            Pack(folder, "mod", DefTypeUnderTest.FileOf(type.OperationOn("patch", type.Nobody)),
                dependsOn: "base"),
        ],
        "an add of an id an earlier pack declared" =>
        [
            Pack(folder, "base", DefTypeUnderTest.FileOf(type.DefOf(type.DefId.ToString()))),
            Pack(folder, "mod", DefTypeUnderTest.FileOf(type.OperationOn("add", type.DefId.ToString())),
                dependsOn: "base"),
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(seed), seed, "no pack set is seeded with that"),
    };

    private static string Pack(PackFolder folder, string id, string defs, string dependsOn = "") =>
        folder.Pack(id, PackFolder.Manifest(id, dependencies: dependsOn), (Defs, defs));

    /// <summary>
    /// A registry holding the base pack's def types and the mod's, each through the one public call.
    /// </summary>
    /// <summary>
    /// The modules whose def types the run has: the only place a verb's def types come from, as a mod's are.
    /// </summary>
    private static ModuleCatalog Catalog() => new(() => new SampleModule(), () => new WidgetModule());

    /// <summary>
    /// The def types those same modules bring, for a load that is driven without the verb.
    /// </summary>
    private static DefTypeRegistry Registered() =>
        ModuleDefTypes.Of(new SampleModule(), new WidgetModule());

    private static (int ExitCode, string Output, string Error) Validate(string[] packs)
    {
        string[] arguments = ["content", "validate", .. packs, "--json"];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, TimeProvider.System, Catalog());
        TestContext.Out.WriteLine($"econ content validate {string.Join(' ', packs)} --json -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.ToString()));
}
