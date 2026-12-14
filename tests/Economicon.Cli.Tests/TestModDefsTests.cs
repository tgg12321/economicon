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
/// A mod brings a kind of content of its own and gets what an engine def type gets: its defs load and bind
/// through the same public registry, and a mistake in its files is reported exactly as the same mistake in the
/// base pack's files is - the same kind, the same stage, the same line and column, and the same shape of IDs
/// (work/m3-defs-binding/goal.md, "A mod can use it"). The mod is <c>testmods/TestMod</c>, which reaches the
/// engine through the public API of Economicon.Core, Economicon.Sim and Economicon.Content alone.
/// </summary>
public class TestModDefsTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int ContentFaults = 1;

    private const string Defs = "defs/one.json";

    private static readonly long[] TheTrailOfTheWidget = [1, 2];

    private static readonly DefTypeUnderTest Sample = DefTypeUnderTest.Sample;

    private static readonly DefTypeUnderTest Mod = DefTypeUnderTest.Mod;

    /// <summary>
    /// Every fault kind stage (b) reports, with the line it is reported at and which field it is about.
    /// </summary>
    private static readonly (string Seed, string Kind, int Line, string Field)[] EveryDefFault =
    [
        ("a def file nobody closed", "unclosed-array", 1, ""),
        ("a field nobody declared", "unknown-field", 5, "nope"),
        ("a field of the wrong type", "wrong-field-type", 7, "truth"),
        ("a field written as null", "wrong-field-type", 8, "words"),
        ("a reference that is not a name", "wrong-field-type", 9, "reference"),
        ("a def id that is not a name", "wrong-field-type", 4, "id"),
        ("a required field left out", "missing-field", 2, "truth"),
        ("a whole number with a fraction", "malformed-number", 5, "whole"),
        ("a number past what the field holds", "malformed-number", 6, "fraction"),
        ("a reference to a def that does not exist", "missing-reference", 9, "reference-nobody"),
    ];

    [Test]
    public void Load_ThePacksDefOfTheModsOwnType_HasTheValueItsFileWroteForEveryFieldKind()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("testmod", PackFolder.Manifest("testmod"), (Defs, Mod.File()));
        using var packs = PackSet.Open([pack]);

        var load = ContentLoad.Of(packs, Registered(), new RuleValueCatalogue([]));

        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        var widget = (WidgetDef)load.Defs.Single().Value;
        Assert.Multiple(() =>
        {
            Assert.That(widget.Batch, Is.EqualTo(1L));
            Assert.That(widget.Price, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "a half");
            Assert.That(widget.Sold, Is.True);
            Assert.That(widget.Name, Is.EqualTo("one"));
            Assert.That(load.Database!.Get<WidgetDef>(widget.MadeIn), Is.SameAs(widget),
                "a reference of the mod's own def type holds the dense ID of the def it names, as a sample "
                + "type's does");
            Assert.That(widget.Trail, Is.EqualTo(TheTrailOfTheWidget));
            Assert.That(widget.Grade.Weight, Is.EqualTo(Fixed64.FromRaw(1L << 30)), "a quarter");
            Assert.That(widget.Grade.Limit, Is.EqualTo(4L));
            Assert.That(widget.Note, Is.Null, "a field the file leaves out reads as nothing");
        });
    }

    [Test]
    public void Load_ThePacksDefOfTheModsOwnType_HasThePackFileAndLineOfEveryValueWrittenForIt()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("testmod", PackFolder.Manifest("testmod"), (Defs, Mod.File()));
        using var packs = PackSet.Open([pack]);

        var bound = ContentLoad.Of(packs, Registered(), new RuleValueCatalogue([])).Defs.Single();

        Assert.Multiple(() =>
        {
            Assert.That(bound.TypeId, Is.EqualTo(WidgetPack.WidgetType));
            Assert.That(bound.Id, Is.EqualTo(Mod.DefId));
            Assert.That(bound.Where.Pack, Is.EqualTo("testmod"));
            Assert.That(bound.Where.Path, Is.EqualTo(Defs));
            Assert.That(bound.WhereOf("batch")?.Line, Is.EqualTo(5));
            Assert.That(bound.WhereOf("grade.limit")?.Line, Is.EqualTo(11));
        });
    }

    // The mod's def type reaches the database through the same path the base pack's does: the slots are
    // handed out pack by pack in load order, by the def's own ID inside a pack, and nothing about either
    // def type is asked beyond what the registry holds (work/m3-defs-database/goal.md, "A mod can use it").
    [Test]
    public void Load_ThePacksOfBothDefTypes_GivesTheModsDefASlotAsItGivesTheBasePacksDefOne()
    {
        using var folder = PackFolder.Create();
        var samplePack = folder.Pack("sample", PackFolder.Manifest("sample"), (Defs, Sample.File()));
        var modPack = folder.Pack("testmod", PackFolder.Manifest("testmod"), (Defs, Mod.File()));
        using var packs = PackSet.Open([modPack, samplePack]);

        var database = ContentLoad.Of(packs, Registered(), new RuleValueCatalogue([])).Database!;

        var foundTheBasePacks = database.TryGetSlot(Sample.DefId, out var basePacksSlot);
        var foundTheMods = database.TryGetSlot(Mod.DefId, out var modsSlot);
        Assert.Multiple(() =>
        {
            Assert.That(database.Count, Is.EqualTo(2));
            Assert.That(foundTheBasePacks, Is.True);
            Assert.That(foundTheMods, Is.True);
            Assert.That(basePacksSlot, Is.EqualTo(0), "the base pack loads first");
            Assert.That(modsSlot, Is.EqualTo(1));
            Assert.That(database.Get<WidgetDef>(modsSlot).Name, Is.EqualTo("one"),
                "the mod's own record type, read by its slot");
        });
    }

    // Content of any pack may refer to content of any other, whichever of the two loads first
    // (work/m3-defs-database/questions.md, A7): the base pack's def names the mod's and the mod's names the
    // base pack's, and the one check over the whole load resolves both.
    [Test]
    public void Load_TheBasePacksDefAndTheModsReferringToEachOther_ResolvesBothAndBuildsTheDatabase()
    {
        using var folder = PackFolder.Create();
        var samplePack = folder.Pack(
            "sample", PackFolder.Manifest("sample"), (Defs, Sample.FileReferringTo(Mod.DefId)));
        var modPack = folder.Pack(
            "testmod", PackFolder.Manifest("testmod"), (Defs, Mod.FileReferringTo(Sample.DefId)));
        using var packs = PackSet.Open([modPack, samplePack]);

        var load = ContentLoad.Of(packs, Registered(), new RuleValueCatalogue([]));

        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        var database = load.Database!;
        var thing = database.Get<ThingDef>(SlotOf(database, Sample.DefId));
        var widget = database.Get<WidgetDef>(SlotOf(database, Mod.DefId));
        Assert.Multiple(() =>
        {
            Assert.That(database.Count, Is.EqualTo(2));
            Assert.That(thing.Needs.DenseId, Is.EqualTo(SlotOf(database, Mod.DefId)),
                "the base pack's reference holds the dense ID of the mod's def");
            Assert.That(widget.MadeIn.DenseId, Is.EqualTo(SlotOf(database, Sample.DefId)),
                "and the mod's holds the base pack's, which is the same resolution either way round");
            Assert.That(database.Get<WidgetDef>(thing.Needs), Is.SameAs(widget));
            Assert.That(database.Get<ThingDef>(widget.MadeIn), Is.SameAs(thing));
            Assert.That(Run(samplePack, modPack).ExitCode, Is.Zero, "and the verb says so too");
        });
    }

    private static int SlotOf(DefDatabase database, NamespacedId id)
    {
        Assert.That(database.TryGetSlot(id, out var slot), Is.True, id.ToString());
        return slot;
    }

    [Test]
    public void ContentValidate_ThePackOfTheModsOwnDefs_ExitsZero_AndSaysTheDefsWereChecked()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("testmod", PackFolder.Manifest("testmod"), (Defs, Mod.File()));

        var run = Run(pack);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    // A def of a mod's own def type prints through the same command the base pack's does, with its own def
    // type, its own slot and the positions of its own values. The two def files are written value for value
    // alike on the same lines, so a difference between the two printed defs is a difference in how the two
    // def types are treated and nothing else (work/m3-defs-database/goal.md, "A mod can use it").
    [Test]
    public void ContentDef_ADefOfTheModsOwnDefType_PrintsAsTheBasePacksDefOfTheSameShapeDoes()
    {
        var inTheMod = PrintedFieldsOf(Mod);
        var inTheBasePack = PrintedFieldsOf(Sample);

        Assert.That(inTheMod, Is.EqualTo(inTheBasePack));
    }

    [Test]
    public void ContentDef_ADefOfTheModsOwnDefType_PrintsItsOwnDefTypeIdAndSlot()
    {
        using var folder = PackFolder.Create();
        var samplePack = folder.Pack("sample", PackFolder.Manifest("sample"), (Defs, Sample.File()));
        var modPack = folder.Pack("testmod", PackFolder.Manifest("testmod"), (Defs, Mod.File()));

        var run = RunDef(Mod.DefId, modPack, samplePack);

        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(def.GetProperty("type").GetString(), Is.EqualTo(WidgetPack.WidgetType.ToString()));
            Assert.That(def.GetProperty("id").GetString(), Is.EqualTo(Mod.DefId.ToString()));
            Assert.That(def.GetProperty("slot").GetInt32(), Is.EqualTo(1), "the base pack loads first");
            Assert.That(def.GetProperty("pack").GetString(), Is.EqualTo("testmod"), "the mod's own pack");
            Assert.That(def.GetProperty("file").GetString(), Is.EqualTo(Defs));
        });
    }

    /// <summary>
    /// What the verb prints for one def of <paramref name="type"/>, field by field: what each field holds,
    /// its value and the line it was written on. The def's own ID stands in for itself, because each def
    /// type's def names its own and the two are the only values the templates do not share.
    /// </summary>
    private static (string Kind, string Value, int Line)[] PrintedFieldsOf(DefTypeUnderTest type)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(type.PackId, PackFolder.Manifest(type.PackId), (Defs, type.File()));

        var run = RunDef(type.DefId, pack);

        using var report = JsonDocument.Parse(run.Output);
        Assert.That(run.ExitCode, Is.Zero, run.Error);
        return [.. report.RootElement.GetProperty("def").GetProperty("fields").GetProperty("shown")
            .EnumerateArray()
            .Select(field => (
                field.GetProperty("kind").GetString()!,
                field.GetProperty("value").GetString()!
                    .Replace(type.DefId.ToString(), "the def itself", StringComparison.Ordinal),
                field.GetProperty("line").GetInt32()))];
    }

    // The point of the item: a modder's mistake is reported exactly as the same mistake in the base pack's
    // own file. The two def files are written from one template, value for value on the same lines, so a
    // difference between the two reports is a difference in how the two def types are treated and nothing
    // else. Without this a def type outside the engine could bind through a path of its own - an engine-only
    // default, a message that names a C# type rather than the def type a file writes - and nothing would say.
    [TestCaseSource(nameof(EveryDefFault))]
    public void ContentValidate_AFaultInTheModsFile_IsReportedAsTheSameFaultInTheBasePacksFileIs(
        (string Seed, string Kind, int Line, string Field) fault)
    {
        var inTheMod = OnlyFaultOf(Mod, fault.Seed);
        var inTheBasePack = OnlyFaultOf(Sample, fault.Seed);

        Assert.Multiple(() =>
        {
            Assert.That(inTheMod.Kind, Is.EqualTo(fault.Kind));
            Assert.That(inTheMod.Kind, Is.EqualTo(inTheBasePack.Kind));
            Assert.That(inTheMod.Stage, Is.EqualTo(inTheBasePack.Stage));
            Assert.That(inTheMod.Line, Is.EqualTo(fault.Line));
            Assert.That(inTheMod.Line, Is.EqualTo(inTheBasePack.Line));
            Assert.That(
                inTheMod.WhatTheColumnPointsAt(Mod.SeededWith(fault.Seed)),
                Is.EqualTo(inTheBasePack.WhatTheColumnPointsAt(Sample.SeededWith(fault.Seed))));
            Assert.That(inTheMod.Path, Is.EqualTo(Defs));
            Assert.That(inTheMod.Path, Is.EqualTo(inTheBasePack.Path));
            Assert.That(inTheMod.Pack, Is.EqualTo("testmod"), "the mod's own pack, not the engine's");
            Assert.That(inTheBasePack.Pack, Is.EqualTo("sample"));
            Assert.That(inTheMod.Ids, Is.EqualTo(Mod.IdsOf(fault.Field)));
            Assert.That(inTheBasePack.Ids, Is.EqualTo(Sample.IdsOf(fault.Field)));
        });
    }

    // The one fault a seeded file gives, read out of the verb's own JSON so that what the test compares is
    // what a modder would see (.claude/rules/visibility.md).
    private static ReportedFault OnlyFaultOf(DefTypeUnderTest type, string seed)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(type.PackId, PackFolder.Manifest(type.PackId), (Defs, type.SeededWith(seed)));

        var run = Run(pack);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
        Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
        return ReportedFault.Of(errors.GetProperty("shown")[0]);
    }

    // The catalog is where a verb's def types come from, so a mod left out of the run is a mod whose def
    // type nothing knows: its defs are reported unknown by the name their file writes, not quietly accepted.
    [Test]
    public void ContentValidate_ThePacksDefsOfATypeNoModuleBrings_ReportsThatDefTypeUnknownByName()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("testmod", PackFolder.Manifest("testmod"), (Defs, Mod.File()));

        var withoutTheMod = Ran(
            ["content", "validate", pack, "--json"], new ModuleCatalog(() => new SampleModule(), () => new WorldSettingsModule()));

        using var report = JsonDocument.Parse(withoutTheMod.Output);
        var fault = report.RootElement.GetProperty("errors").GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(withoutTheMod.ExitCode, Is.EqualTo(ContentFaults), withoutTheMod.Error);
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("unknown-def-type"));
            Assert.That(
                fault.GetProperty("ids").EnumerateArray().Select(id => id.GetString()),
                Does.Contain(WidgetPack.WidgetType.ToString()),
                "the def type the module left out would have brought, named as its file writes it");
            Assert.That(Run(pack).ExitCode, Is.Zero, "and with that module in the catalog the pack validates");
        });
    }

    /// <summary>
    /// The modules whose def types the run has: the only place a verb's def types come from, as a mod's are.
    /// </summary>
    private static ModuleCatalog Catalog() => new(() => new SampleModule(), () => new WidgetModule(), () => new WorldSettingsModule());

    /// <summary>
    /// The def types those same modules bring, for a load that is driven without the verb.
    /// </summary>
    private static DefTypeRegistry Registered() =>
        ModuleDefTypes.Of(new SampleModule(), new WidgetModule(), new WorldSettingsModule());

    private static (int ExitCode, string Output, string Error) RunDef(NamespacedId id, params string[] packs)
        => Ran(["content", "def", "--id", id.ToString(), .. packs, "--json"]);

    private static (int ExitCode, string Output, string Error) Run(params string[] packs)
        => Ran(["content", "validate", .. packs, "--json"]);

    private static (int ExitCode, string Output, string Error) Ran(string[] arguments) =>
        Ran(arguments, Catalog());

    private static (int ExitCode, string Output, string Error) Ran(
        string[] arguments, ModuleCatalog catalog)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, TimeProvider.System, catalog);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
