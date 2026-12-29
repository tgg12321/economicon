// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// The page that shows a game how to draw a world map on a sphere from a record per cell. Every example of it
/// that names a file is a committed file the gate compiles and the engine's own tests draw with, so an
/// example that stops working stops the gate and the page cannot drift away from the engine it documents.
/// </summary>
public class PlanetGuideTests
{
    /// <summary>The page itself.</summary>
    private static string Page => Path.Combine(Worktree.Root, "docs/modding/a-planet-of-cells.md");

    /// <summary>Where the files its examples name are committed: the engine's stand-in presentation mod.</summary>
    private static string TheExamplesMod => Path.Combine(Worktree.Root, "testmods/TestMod.Presentation");

    [Test]
    public void PlanetGuidesExamples_AreTheCommittedFilesTheGateCompiles()
    {
        var examples = ModdingGuide.ReadPage(Page).Files;

        Assert.That(examples, Is.Not.Empty, "the page shows no example naming a file");
        Assert.Multiple(() =>
        {
            foreach (var (path, text) in examples)
            {
                var file = Path.Combine(TheExamplesMod, path);
                Assert.That(File.Exists(file), Is.True, path);

                // Line endings aside: .gitattributes decides those in the checkout, and a page cannot.
                Assert.That(File.ReadAllText(file).ReplaceLineEndings("\n"), Is.EqualTo(text), path);
            }
        });
    }
}
