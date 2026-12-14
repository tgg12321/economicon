// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The sample data mod through <c>econ content def</c>: the def the mod patched and the child that inherits
/// from it, each field beside the pack, file and line its value really came from - its own file, the file of
/// the def it inherits from, or the mod's patch (work/m3-inheritance-patching/goal.md, "In the database, and
/// visible"). The def types reach the verb in-process until the mod loader exists, as they do for the
/// stage-(b) tests.
/// </summary>
public class SampleDataModDefPrintTests
{
    private const string Pack = "sample";
    private const string Mod = "sample.mod";
    private const string Variants = "defs/variants.json";
    private const string Changes = "defs/changes.json";
    private const string Parent = "sample:thing-parent";
    private const string Heir = "sample:thing-heir";
    private const string World = "defs/world.json";
    private const string WorldSettings = "sample:world";

    /// <summary>How much of a list one page holds where the command line asks for no other size.</summary>
    private const int DefaultPage = 50;

    // The def the mod patches: the field the patch wrote comes from the mod's own file and line, and every
    // field the patch left alone still comes from the file of the pack that declared the def.
    [TestCase("rate", "3.5000000000", Mod, Changes, 52)]
    [TestCase("count", "4", Pack, Variants, 9)]
    [TestCase("label", "the def the two below build on", Pack, Variants, 12)]
    [TestCase("needs", "sample:thing-001", Pack, Variants, 13)]
    [TestCase("measure.limit", "6", Pack, Variants, 15)]
    public void ContentDef_TheDefTheDataModPatched_PrintsEachFieldWhereItsValueCameFrom(
        string path, string value, string pack, string file, int line)
    {
        var run = Print(Parent);

        using var report = JsonDocument.Parse(run.Output);
        var field = Field(report.RootElement.GetProperty("def"), path);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(field.GetProperty("value").GetString(), Is.EqualTo(value));
            Assert.That(field.GetProperty("pack").GetString(), Is.EqualTo(pack));
            Assert.That(field.GetProperty("file").GetString(), Is.EqualTo(file));
            Assert.That(field.GetProperty("line").GetInt32(), Is.EqualTo(line));
        });
    }

    // A child of that def: the field it writes itself is its own, the field it leaves out comes from the
    // mod's patch of its parent, and the rest come from where its parent was declared. Three packs' and
    // files' worth of places in one printed def is what tells a modder which change reached this def.
    [TestCase("label", "a def that takes its parent's rate", Pack, Variants, 23)]
    [TestCase("rate", "3.5000000000", Mod, Changes, 52)]
    [TestCase("count", "4", Pack, Variants, 9)]
    [TestCase("needs", "sample:thing-001", Pack, Variants, 13)]
    public void ContentDef_TheChildOfTheDefTheDataModPatched_PrintsEachFieldWhereItsValueCameFrom(
        string path, string value, string pack, string file, int line)
    {
        var run = Print(Heir);

        using var report = JsonDocument.Parse(run.Output);
        var field = Field(report.RootElement.GetProperty("def"), path);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(field.GetProperty("value").GetString(), Is.EqualTo(value));
            Assert.That(field.GetProperty("pack").GetString(), Is.EqualTo(pack));
            Assert.That(field.GetProperty("file").GetString(), Is.EqualTo(file));
            Assert.That(field.GetProperty("line").GetInt32(), Is.EqualTo(line));
        });
    }

    // The engine's own numbers for a world, printed the way any other def is: the one the mod patched comes
    // from the mod's file and line, the five it left alone from the base pack's. This is how an agent or a
    // modder sees which pack a world's chunk size really came from (goal.md, T4).
    [TestCase("chunkSize", "128", Mod, Changes, 60)]
    [TestCase("storeHashInterval", "3", Pack, World, 10)]
    [TestCase("commandCapacity", "32", Pack, World, 11)]
    [TestCase("commandPayloadByteCapacity", "512", Pack, World, 12)]
    [TestCase("commandPayloadByteLimit", "48", Pack, World, 13)]
    [TestCase("eventCapacity", "24", Pack, World, 14)]
    public void ContentDef_TheWorldSettingsTheDataModPatched_PrintsEachFieldWhereItsValueCameFrom(
        string path, string value, string pack, string file, int line)
    {
        var run = Print(WorldSettings);

        using var report = JsonDocument.Parse(run.Output);
        var field = Field(report.RootElement.GetProperty("def"), path);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(field.GetProperty("value").GetString(), Is.EqualTo(value));
            Assert.That(field.GetProperty("pack").GetString(), Is.EqualTo(pack));
            Assert.That(field.GetProperty("file").GetString(), Is.EqualTo(file));
            Assert.That(field.GetProperty("line").GetInt32(), Is.EqualTo(line));
        });
    }

    // Bounded output: a page of the fields, how many there are in all and which part of it this is
    // (.claude/rules/visibility.md).
    [Test]
    public void ContentDef_ADefOfTheDataModsSet_PrintsOnePageOfFieldsAndHowManyThereAreInAll()
    {
        var run = Print(Parent);

        using var report = JsonDocument.Parse(run.Output);
        var fields = report.RootElement.GetProperty("def").GetProperty("fields");
        Assert.Multiple(() =>
        {
            Assert.That(fields.GetProperty("limit").GetInt32(), Is.EqualTo(DefaultPage));
            Assert.That(fields.GetProperty("skipped").GetInt32(), Is.Zero);
            Assert.That(fields.GetProperty("total").GetInt32(), Is.LessThanOrEqualTo(DefaultPage));
            Assert.That(
                fields.GetProperty("shown").GetArrayLength(),
                Is.EqualTo(fields.GetProperty("total").GetInt32()));
        });
    }

    /// <summary>One printed field of a def, by its path, which is what the verb's own JSON holds it under.</summary>
    private static JsonElement Field(JsonElement def, string path)
    {
        var found = def.GetProperty("fields").GetProperty("shown").EnumerateArray()
            .Where(field => string.Equals(field.GetProperty("path").GetString(), path, StringComparison.Ordinal))
            .ToArray();
        Assert.That(found, Has.Length.EqualTo(1), path);
        return found[0];
    }

    private static (int ExitCode, string Output, string Error) Print(string id)
    {
        string[] arguments =
            ["content", "def", "--id", id, BasePack.Folder, SampleDataModValidateTests.Folder, "--json"];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            arguments, output, error, TimeProvider.System, new ModuleCatalog(() => new SampleModule(), () => new WorldSettingsModule()));
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
