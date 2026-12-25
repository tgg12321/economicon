// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The sample screen's base pack and its data mod through the verb a modder and an agent run (goal
/// work/m5-sample-screen, T8): the two together are read with no fault and every change the mod makes is
/// named against the mod's own file and line, so a modder can see which pack a colour, a holder or a widget
/// came from without starting the game. The mod on its own names the pack it needs and exits with a fault,
/// because a mod is read with what it patches and never alone.
/// </summary>
public class SampleScreenModPackValidateTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int Ok = 0;

    private const int ContentFaults = 1;

    private const string BasePackId = "samplescreen";

    private const string ModPackId = "samplescreen.mod";

    private const string TheModsFile = "defs/changes.json";

    private static readonly string[] TheBasePackThenTheMod = [BasePackId, ModPackId];

    [Test]
    public void ContentValidate_TheScreensPackAndItsDataMod_ExitsZeroAndReadsBothInLoadOrder()
    {
        var run = Validate(TheBasePack, TheMod);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(
                report.RootElement.GetProperty("packs").GetProperty("shown").EnumerateArray()
                    .Select(pack => pack.GetProperty("id").GetString()),
                Is.EqualTo(TheBasePackThenTheMod));
        });
    }

    /// <summary>
    /// The colours the mod patched, each at the line of the mod's own file that wrote it, with the fields it
    /// left alone still answering for the base pack: a modder chasing a colour is told which pack won.
    /// </summary>
    [TestCase("samplescreen:plain-button", "surface", ModPackId, TheModsFile)]
    [TestCase("samplescreen:plain-button", "hoveredSurface", ModPackId, TheModsFile)]
    [TestCase("samplescreen:plain-button", "foreground", ModPackId, TheModsFile)]
    [TestCase("samplescreen:plain-button", "accent", BasePackId, "defs/look.json")]
    [TestCase("samplescreen:plain-line-chart", "grid", ModPackId, TheModsFile)]
    [TestCase("samplescreen:plain-text", "foreground", ModPackId, TheModsFile)]
    public void ContentDef_AStyleTheModPatched_NamesTheModsOwnFileAndLineForTheFieldsItWrote(
        string style, string field, string pack, string file)
    {
        var run = Run(["content", "def", "--id", style, TheBasePack, TheMod, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var written = FieldOf(report.RootElement.GetProperty("def"), field);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(written.GetProperty("pack").GetString(), Is.EqualTo(pack));
            Assert.That(written.GetProperty("file").GetString(), Is.EqualTo(file));
            Assert.That(written.GetProperty("line").GetInt32(), Is.GreaterThan(0));
        });
    }

    /// <summary>The moved widget, which is one field of a def the base pack wrote and the mod patched.</summary>
    [Test]
    public void ContentDef_TheWidgetTheModMoved_NamesTheModForItsHolderAndTheBasePackForItsKind()
    {
        var run = Run(["content", "def", "--id", "samplescreen:hold", TheBasePack, TheMod, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(FieldOf(def, "holder").GetProperty("value").GetString(),
                Is.EqualTo("samplescreen:notes-tab"));
            Assert.That(FieldOf(def, "holder").GetProperty("pack").GetString(), Is.EqualTo(ModPackId));
            Assert.That(FieldOf(def, "holder").GetProperty("file").GetString(), Is.EqualTo(TheModsFile));
            Assert.That(FieldOf(def, "kind").GetProperty("pack").GetString(), Is.EqualTo(BasePackId));
        });
    }

    /// <summary>The screen the mod adds whole, which the tool lists beside the game's own.</summary>
    [Test]
    public void ContentValidate_TheScreensPackAndItsDataMod_ListsTheScreenTheModAdds()
    {
        var run = Validate(TheBasePack, TheMod);

        using var report = JsonDocument.Parse(run.Output);
        Assert.That(
            report.RootElement.GetProperty("presentation").GetProperty("screens").GetProperty("shown")
                .EnumerateArray().Select(screen => screen.GetProperty("id").GetString()),
            Does.Contain("samplescreen.mod:notes").And.Contain("samplescreen:main"));
    }

    [Test]
    public void ContentValidate_TheDataModOnItsOwn_ExitsWithAFaultNamingThePackItDependsOn()
    {
        var run = Validate(TheMod);

        using var report = JsonDocument.Parse(run.Output);
        var fault = report.RootElement.GetProperty("errors").GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.False);
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("missing-dependency"));
            Assert.That(fault.GetProperty("message").GetString(), Does.Contain(BasePackId));
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo(ModPackId));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo("pack.json"));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.GreaterThan(0));
        });
    }

    /// <summary>One field of a printed def by the path it was written under.</summary>
    private static JsonElement FieldOf(JsonElement def, string path) =>
        def.GetProperty("fields").GetProperty("shown").EnumerateArray().Single(
            field => string.Equals(field.GetProperty("path").GetString(), path, StringComparison.Ordinal));

    // Where the two packs are: copied beside the tests, as the committed test packs are, so a run reads the
    // same bytes on every machine from a path no checkout layout decides.
    private static string TheBasePack =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleScreenPack", "pack");

    private static string TheMod =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleScreenModPack", "pack");

    private static (int ExitCode, string Output, string Error) Validate(params string[] packs) =>
        Run(["content", "validate", .. packs, "--json"]);

    private static (int ExitCode, string Output, string Error) Run(string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
