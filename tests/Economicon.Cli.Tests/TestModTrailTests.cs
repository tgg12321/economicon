// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in mod's own section of the hash trail (testmods/TestMod), declared through the same public
/// declaration the engine's sections use and handed to <c>econ hash-trail</c> in-process the way its
/// benchmark scenarios are handed to <c>econ bench</c> (TestModBenchTests).
/// </summary>
public class TestModTrailTests
{
    private const string ModSection = "testmod:widgets";

    // The smallest input set that still writes every section: what this fixture asks of the engine's trail is
    // that adding a section after it moves none of its bytes, and that holds whatever each row folds over. A
    // bigger set only costs the fast tier time - 1,024 inputs took 1.6 s inside the inner fast run on Ubuntu
    // CI, over the 1 s rule (progress.md, T7).
    private const int FewInputs = 16;

    private const int SampleLines = 4;

    // A prefix of the core-load section's ticks, for the same reason the input set above is a small one: what
    // this fixture asks of the engine's trail holds at any number of them, and a world of the section's size
    // costs the fast tier more than every row above folded together.
    private const int FewCoreLoadTicks = 1;

    [Test]
    public void Section_TheModsOwn_IsNamedInTheModsOwnPack()
    {
        Assert.That(WidgetTrail.Section().Name, Is.EqualTo(ModSection));
    }

    [Test]
    public void Section_TheModsOwn_WritesEveryLineUnderItsOwnNameAndEndsItWithALineFeedAlone()
    {
        var bytes = BytesOf(WidgetTrail.Section());

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Not.Empty);
            Assert.That(bytes, Has.None.EqualTo((byte)'\r'));
            Assert.That(bytes[^1], Is.EqualTo((byte)'\n'));
            Assert.That(
                Encoding.UTF8.GetString(bytes).Split('\n', StringSplitOptions.RemoveEmptyEntries),
                Is.All.StartsWith(ModSection + " "));
        });
    }

    // What outcome 7 asks of a mod's section: the engine's own bytes are what they were without it, so a mod
    // can add a section without moving any comparison the engine's sections are in.
    [Test]
    public void Trail_WithTheModsSectionAdded_LeavesEveryEngineSectionsBytesUnchanged()
    {
        var engineAlone = BytesOf(EngineTrail.Sections(FewInputs, SampleLines, FewCoreLoadTicks));

        var withTheMod = BytesOf([.. EngineTrail.Sections(FewInputs, SampleLines, FewCoreLoadTicks), WidgetTrail.Section()]);

        Assert.That(withTheMod[..engineAlone.Length], Is.EqualTo(engineAlone));
        Assert.That(
            Encoding.UTF8.GetString(withTheMod[engineAlone.Length..])
                .Split('\n', StringSplitOptions.RemoveEmptyEntries),
            Is.All.StartsWith(ModSection + " "));
    }

    // Handed to the verb in-process, over the whole input set the verb writes: the slow tier, as the verb's
    // own tests are.
    [Test]
    [Category("Slow")]
    public void HashTrail_HandedTheModsSection_WritesItAfterTheEnginesAndSummarizesItWithThem()
    {
        using var folder = TrailFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["hash-trail", "engine", "--out", folder.Trail, "--json"],
            output,
            error,
            WidgetTrail.Section());

        Assert.That(exitCode, Is.Zero, error.ToString());
        var bytes = File.ReadAllBytes(folder.Trail);
        using var summary = JsonDocument.Parse(output.ToString());
        var sections = summary.RootElement.GetProperty("sections").EnumerateArray()
            .Select(section => section.GetProperty("section").GetString())
            .ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Has.None.EqualTo((byte)'\r'));
            Assert.That(Encoding.UTF8.GetString(bytes), Does.Contain("\n" + ModSection + " "));
            Assert.That(sections[^1], Is.EqualTo(ModSection));
        });
    }

    private static byte[] BytesOf(params HashTrailSection[] sections)
    {
        using var output = new MemoryStream();
        HashTrail.Write(output, sections);

        return output.ToArray();
    }
}
