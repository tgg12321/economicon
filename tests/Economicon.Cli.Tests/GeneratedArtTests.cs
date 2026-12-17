// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The art the rendering suite's <c>art-load</c> scenario draws under: generated into a pack of its own, so
/// the scenario's textures are read the way a game's and a mod's are (goal.md, *Moddability*) rather than
/// through a path only the benchmark knows.
/// </summary>
public class GeneratedArtTests
{
    private const int Textures = 2;
    private const int Side = 64;

    private GeneratedArt _art = null!;

    [SetUp]
    public void GenerateTheArt() => _art = new GeneratedArt(Textures, Side);

    [TearDown]
    public void DeleteTheArt() => _art.Dispose();

    [Test]
    public void Source_ForOneOfTheGeneratedIds_ReadsItOutOfTheScenariosOwnPack()
    {
        var file = _art.Source(_art.Ids[0]);

        using (file.Bytes)
        {
            Assert.Multiple(() =>
            {
                Assert.That(file.Pack, Is.EqualTo("bench"));
                Assert.That(file.Name, Is.EqualTo("art/bench/art-0.png"));
            });
        }
    }

    [Test]
    public void Source_ForEveryGeneratedId_ReadsAPictureOfTheSideItWasAskedFor()
    {
        var decoder = new PngDecoder();

        foreach (var id in _art.Ids)
        {
            var file = _art.Source(id);
            using (file.Bytes)
            {
                var picture = decoder.Read(file.Bytes, file.Name);
                Assert.Multiple(() =>
                {
                    Assert.That(picture.Width, Is.EqualTo(Side));
                    Assert.That(picture.Height, Is.EqualTo(Side));
                });
            }
        }
    }

    [Test]
    public void Source_ForAnIdNoGeneratedFileIsFor_SaysSoRatherThanReadingSomeOtherPacksArt()
    {
        var missing = new NamespacedId("bench:art-nothing-painted");

        Assert.That(() => _art.Source(missing), Throws.Exception.Message.Contains(missing.ToString()));
    }
}
