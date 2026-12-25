// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

// The field hands its sprites to the renderer one run a texture, so the runs together have to be every
// sprite it holds, exactly once, each in the run of the texture it is drawn from (T16).
public class SpriteFieldTests
{
    // A target large enough for a sprite to have somewhere to move on both axes.
    private const int Side = 256;

    // A count that is not a whole number of textures, so a run that is one sprite short or one sprite long
    // shows up: the scenes themselves draw counts that divide evenly and would hide it.
    private const int Sprites = (SpriteField.Textures * 3) + 5;

    [Test]
    public void RunOf_OfAFieldWhoseSpritesDoNotDivideByItsTextures_GivesEveryOneOfThemExactlyOnce()
    {
        using var field = new SpriteField(Sprites, Side, Side);

        var runs = Enumerable.Range(0, SpriteField.Textures).Select(texture => field.RunOf(texture).ToArray()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(runs.Sum(run => run.Length), Is.EqualTo(Sprites), "the runs are not the whole field");
            Assert.That(
                runs.SelectMany(run => run).Distinct().Count(),
                Is.EqualTo(Sprites),
                "a sprite is in two runs or in none");
            Assert.That(
                runs.Select((run, texture) => run.All(sprite => sprite.SortKey == texture)),
                Has.All.True,
                "a run holds a sprite of another texture");
            Assert.That(runs.Select(run => run.Length), Has.None.Zero, "a texture was left with no sprites");
        });
    }
}
