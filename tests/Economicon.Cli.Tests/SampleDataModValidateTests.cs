// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The sample base pack and the sample data mod through the verb a modder and an agent run: the two packs in
/// load order, every change the mod makes applied, and no fault
/// (work/m3-inheritance-patching/goal.md, "How the owner will check it"). The def types reach the verb
/// in-process until the mod loader exists, as they do for the stage-(b) tests.
/// </summary>
public class SampleDataModValidateTests
{
    private static readonly string[] TheBasePackThenTheMod = ["sample", "sample.mod"];

    /// <summary>The def that gives the engine's autosave fill step its starting value.</summary>
    private const string TheFillStepDefault = "sample:autosave-fill-step-default";

    /// <summary>The def holding the engine's own numbers for a world built from these packs.</summary>
    private const string TheWorld = "sample:world";

    [Test]
    public void ContentValidate_TheSampleBasePackAndTheDataMod_ExitsZero_AndChecksBothPacksInLoadOrder()
    {
        var run = Validate();

        using var report = JsonDocument.Parse(run.Output);
        var packs = report.RootElement.GetProperty("packs");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(
                packs.GetProperty("shown").EnumerateArray().Select(pack => pack.GetProperty("id").GetString()),
                Is.EqualTo(TheBasePackThenTheMod));
        });
    }

    // The bug this catches: a modder with no way to see which pack a balance number came from, who would
    // have to build a world and read its tunables to find out whether his patch landed.
    [Test]
    public void ContentDef_TheTunableDefaultTheModPatched_PrintsTheModsValueAndNamesTheModAsWhereItCameFrom()
    {
        var run = Run(["content", "def", "--id", TheFillStepDefault, BasePack.Folder, Folder, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        var value = FieldOf(def, "value");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(def.GetProperty("type").GetString(), Is.EqualTo("engine:tunable-default-whole"));
            Assert.That(def.GetProperty("pack").GetString(), Is.EqualTo("sample"), "where the def was declared");
            Assert.That(value.GetProperty("value").GetString(), Is.EqualTo("23"));
            Assert.That(value.GetProperty("pack").GetString(), Is.EqualTo("sample.mod"), "whose value won");
        });
    }

    // The bug this catches: the shipped binary not knowing the sample packs' def types, so the owner's own
    // content check reports every def of them as one of a type nobody registered and exits with faults.
    [Test]
    public void ContentValidate_ThroughTheShippedCatalog_ExitsZero_AndReadsTheSamplePacksDefs()
    {
        var run = RunWith(
            ModuleCatalog.OfTheEngine, ["content", "validate", BasePack.Folder, Folder, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    // The bug this catches: a content check that calls a pack set sound without saying what a world built
    // from it would run on, leaving a modder to build a world to find out whether his patch landed.
    [Test]
    public void ContentValidate_TheSampleBasePackAndTheDataMod_ListsTheWorldSettingsAndTunableDefaultWithTheModsValues()
    {
        var run = RunWith(
            ModuleCatalog.OfTheEngine, ["content", "validate", BasePack.Folder, Folder, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var defs = report.RootElement.GetProperty("engineDefs").GetProperty("shown").EnumerateArray().ToArray();
        var settings = defs.Single(
            def => string.Equals(def.GetProperty("id").GetString(), TheWorld, StringComparison.Ordinal));
        var fillStep = defs.Single(
            def => string.Equals(def.GetProperty("id").GetString(), TheFillStepDefault, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(
                defs.Select(def => def.GetProperty("id").GetString()),
                Is.EqualTo(new[] { TheWorld, TheFillStepDefault }),
                "the engine's own defs in the order the packs declare them");
            Assert.That(settings.GetProperty("type").GetString(), Is.EqualTo("engine:world-settings"));
            Assert.That(FieldOf(settings, "chunkSize").GetProperty("value").GetString(), Is.EqualTo("128"));
            Assert.That(
                FieldOf(settings, "chunkSize").GetProperty("pack").GetString(),
                Is.EqualTo("sample.mod"),
                "whose value a world would run on");
            Assert.That(
                FieldOf(settings, "storeHashInterval").GetProperty("pack").GetString(),
                Is.EqualTo("sample"),
                "a setting the mod left alone");
            Assert.That(FieldOf(fillStep, "value").GetProperty("value").GetString(), Is.EqualTo("23"));
            Assert.That(FieldOf(fillStep, "value").GetProperty("pack").GetString(), Is.EqualTo("sample.mod"));
        });
    }

    /// <summary>One field of a printed def by the path it was written under.</summary>
    private static JsonElement FieldOf(JsonElement def, string path) =>
        def.GetProperty("fields").GetProperty("shown").EnumerateArray().Single(
            field => string.Equals(field.GetProperty("path").GetString(), path, StringComparison.Ordinal));

    /// <summary>
    /// Where the mod's files are: copied beside the tests, as the committed test packs are, so a run reads
    /// the same bytes on every machine from a path no checkout layout decides.
    /// </summary>
    internal static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    private static (int ExitCode, string Output, string Error) Validate() =>
        Run(["content", "validate", BasePack.Folder, Folder, "--json"]);

    private static (int ExitCode, string Output, string Error) Run(string[] arguments) =>
        RunWith(new ModuleCatalog(() => new SampleModule(), () => new EngineDefsModule()), arguments);

    private static (int ExitCode, string Output, string Error) RunWith(
        ModuleCatalog catalog, string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, TimeProvider.System, catalog);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
