// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What <c>docs/guide/updating-the-engine.md</c> tells a game author about his saves, held to what the engine
/// really does with one: a save's head records the engine's simulation version, and a build whose number
/// differs refuses the save before any of the world reaches a store. The page once said the opposite, and
/// nothing caught it, because the page is unnumbered and the guide's walk skips it
/// (work/m7-new-game-guide/goal.md, <i>Updating the engine</i>).
/// </summary>
public class UpdatePageTests
{
    private const string Page = "docs/guide/updating-the-engine.md";

    /// <summary>The heading of the section that says what a move leaves alone.</summary>
    private const string WhatAnUpdateDoesNotTouch = "## What an update does not touch";

    /// <summary>The heading of the section that says what a move can end.</summary>
    private const string WhatAnUpdateCanEnd = "## What an update can end: your saves";

    /// <summary>Where the refusal the page describes lives, so a reader of either finds the other.</summary>
    private const string TheRefusalsSource = "src/Economicon.Persistence/SaveMetadata.cs";

    [Test]
    public void ThePageOnSaves_NamesTheSimulationVersionAndThatADifferingBuildRefusesTheSave()
    {
        var saves = SectionUnder(WhatAnUpdateCanEnd);

        Assert.Multiple(() =>
        {
            Assert.That(
                saves,
                Does.Contain("simulation version"),
                $"\"{WhatAnUpdateCanEnd}\" of {Page} no longer names the simulation version, which is the "
                    + "one thing in a save's head that an engine update can move.");
            Assert.That(
                saves,
                Does.Contain("refuses"),
                $"\"{WhatAnUpdateCanEnd}\" of {Page} no longer says that a build of another simulation "
                    + "version refuses the save.");
        });
    }

    [Test]
    public void ThePageOnSaves_NamesWhatAGameAuthorDoesWhenThatNumberMoves() =>
        Assert.That(
            ChoicesIn(SectionUnder(WhatAnUpdateCanEnd)),
            Is.GreaterThanOrEqualTo(2),
            $"\"{WhatAnUpdateCanEnd}\" of {Page} names fewer than two choices, so a game author is told his "
                + "saves can end and not what to do about it.");

    [Test]
    public void WhatThePageSaysAnUpdateDoesNotTouch_DoesNotIncludeSaves() =>
        Assert.That(
            SectionUnder(WhatAnUpdateDoesNotTouch),
            Does.Not.Contain("save"),
            $"\"{WhatAnUpdateDoesNotTouch}\" of {Page} counts saves among what a move leaves alone. An "
                + $"update that raises the engine's simulation version ends them ({TheRefusalsSource}).");

    // The page is written around a refusal in the engine. If that refusal goes, the page is wrong again in
    // the other direction, so the page's own test is where a reader of the engine is sent back to it.
    [Test]
    public void TheRefusalThePageDescribes_IsStillWhatTheEngineDoes()
    {
        var source = File.ReadAllText(Path.Combine(Worktree.Root, TheRefusalsSource));

        Assert.Multiple(() =>
        {
            Assert.That(
                source,
                Does.Contain("RefuseAnotherSimulationVersion("),
                $"{TheRefusalsSource} no longer refuses a save of another simulation version, so "
                    + $"\"{WhatAnUpdateCanEnd}\" of {Page} describes something the engine has stopped doing.");
            Assert.That(
                source,
                Does.Contain("EngineInfo.SimulationVersion"),
                $"{TheRefusalsSource} no longer judges a save against the engine's own simulation version, "
                    + $"so {Page} is telling a game author to expect a refusal by a number nothing reads.");
        });
    }

    // The page from the heading to the next one of its level, which is the whole of what it says there.
    private static string SectionUnder(string heading)
    {
        var page = File.ReadAllText(Path.Combine(Worktree.Root, Page));
        var at = page.IndexOf(heading, StringComparison.Ordinal);

        Assert.That(at, Is.GreaterThanOrEqualTo(0), $"{Page} has no section \"{heading}\".");

        var section = page[(at + heading.Length)..];
        var next = section.IndexOf("\n## ", StringComparison.Ordinal);
        return next >= 0 ? section[..next] : section;
    }

    // A choice as the page offers one: a bullet whose label is in bold.
    private static int ChoicesIn(string section) =>
        section.Split('\n').Count(static line => line.StartsWith("- **", StringComparison.Ordinal));
}
