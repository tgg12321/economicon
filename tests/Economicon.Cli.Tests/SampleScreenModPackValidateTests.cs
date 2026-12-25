// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The sample screen's data mod through the verb a modder and an agent run over a layout pack: read with the
/// pack it patches, every screen of the set listed, and no fault. The mod is a pack of files alone, so this
/// is the only test file that may name it (Economicon.Quality.Tests/SamplePackNamesTests) and the sweep over
/// the committed layout packs (ContentValidateLayoutPackTests) leaves it out.
/// </summary>
public class SampleScreenModPackValidateTests
{
    private static readonly string[] TheBaseScreenThenTheModsOwn = ["samplescreen:main", "samplescreen.mod:notes"];

    // The bug this catches: a mod whose layout the engine's own tool cannot read - a widget moved under a
    // holder it misnames, or a screen its button opens that no pack of the load declares - passing because
    // nothing ever hands the two packs to the verb a modder would run.
    [Test]
    public void ContentValidate_TheSampleScreenPackAndItsDataMod_ExitsZero_AndListsTheModsScreenBesideTheBaseOne()
    {
        var run = Validate();

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(
                report.RootElement.GetProperty("presentation").GetProperty("screens").GetProperty("shown")
                    .EnumerateArray().Select(screen => screen.GetProperty("id").GetString()),
                Is.EquivalentTo(TheBaseScreenThenTheModsOwn));
        });
    }

    /// <summary>
    /// Where the two packs' files are: copied beside the tests, as the committed test packs are, so a run
    /// reads the same bytes on every machine from a path no checkout layout decides.
    /// </summary>
    private static string FolderOf(string pack) =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", pack, "pack");

    private static (int ExitCode, string Output, string Error) Validate()
    {
        string[] arguments =
        [
            "content", "validate", FolderOf("SampleScreenPack"), FolderOf("SampleScreenModPack"), "--json",
        ];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
