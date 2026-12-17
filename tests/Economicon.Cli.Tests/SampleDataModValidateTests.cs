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
        var fields = def.GetProperty("fields").GetProperty("shown");
        var value = fields.EnumerateArray().Single(field => string.Equals(field.GetProperty("path").GetString(), "value", StringComparison.Ordinal));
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
