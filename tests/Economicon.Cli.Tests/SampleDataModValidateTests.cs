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

    /// <summary>
    /// Where the mod's files are: copied beside the tests, as the committed test packs are, so a run reads
    /// the same bytes on every machine from a path no checkout layout decides.
    /// </summary>
    internal static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    private static (int ExitCode, string Output, string Error) Validate()
    {
        string[] arguments = ["content", "validate", BasePack.Folder, Folder, "--json"];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            arguments, output, error, TimeProvider.System, new ModuleCatalog(() => new SampleModule(), () => new WorldSettingsModule()));
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
