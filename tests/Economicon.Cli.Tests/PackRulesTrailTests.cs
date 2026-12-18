// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using NUnit.Framework;
using FileTrail = Economicon.Core.HashTrail;

namespace Economicon.Cli.Tests;

/// <summary>
/// The trail's <c>pack-rules</c> section: the sample world ticked twice, once from the base pack alone and
/// once with every other sample pack over it, which is what CI compares between Windows, Linux, macOS ARM64
/// and the native build (goal.md, *Done when*, "The same trail on every operating system"). The two lines
/// differing is the proof that a pack of files alone changes the world a run produces; that they are the
/// same four times over is the proof that the change is the same on every machine.
/// </summary>
public class PackRulesTrailTests
{
    private const string Section = "engine:pack-rules";

    private const string TheBasePackAlone = "base-pack";

    private const string TheBasePackAndTheModsOverIt = "base-pack-and-mods";

    // What the sample packs hold, as the sample content tests count them: ten defs in the base pack, and
    // eleven once the pack over it has added its two and removed one.
    private const int DefsOfTheBasePack = 10;

    private const int DefsOfBothPacks = 11;

    private const int PacksOfTheSecondLoad = 2;

    [Test]
    public void ThePacksOverTheBasePack_AreFoundBesideTheBinary_SoNeitherLineIsWrittenOverNothing() =>
        Assert.That(PackRulesTrail.ThePacksOverTheBasePack(), Is.Not.Empty);

    [Test]
    public void Section_HoldsOneLinePerLoad_TheBasePackAloneThenTheSamePackWithTheOnesOverIt()
    {
        var lines = LinesOf(PackRulesTrail.Section());

        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(
                lines[0],
                Does.StartWith(
                    $"{Section} {TheBasePackAlone} packs=1 defs={DefsOfTheBasePack} "
                        + $"ticks={PackRulesTrail.Ticks} ok "));
            Assert.That(
                lines[1],
                Does.StartWith(
                    $"{Section} {TheBasePackAndTheModsOverIt} packs={PacksOfTheSecondLoad} "
                        + $"defs={DefsOfBothPacks} ticks={PackRulesTrail.Ticks} ok "));
        });
    }

    // The section's whole point: a world the pack over the base pack changed ends on another number, so the
    // trail CI compares carries the change a data pack made and would carry it differently if a machine ran
    // those rules differently.
    [Test]
    public void Section_TheLineOfTheLoadWithThePacksOverIt_EndsOnAnotherHashThanTheBasePacksOwn()
    {
        var lines = LinesOf(PackRulesTrail.Section());

        var hashes = lines.Select(line => line.Split(' ')[^1]).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(hashes[1], Is.Not.EqualTo(hashes[0]));
            Assert.That(hashes, Is.All.Match("^[0-9a-f]{16}$"));
        });
    }

    // One machine's own two runs agreeing is what the comparison between four machines rests on.
    [Test]
    public void Section_WrittenTwiceInOneProcess_HoldsTheSameLines()
    {
        var first = LinesOf(PackRulesTrail.Section());

        var second = LinesOf(PackRulesTrail.Section());

        Assert.That(second, Is.EqualTo(first).And.Not.Empty);
    }

    private static string[] LinesOf(HashTrailSection section)
    {
        using var output = new MemoryStream();
        FileTrail.Write(output, section);

        return Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
