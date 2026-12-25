// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>What a command line asks a run of the game for, and what it refuses.</summary>
public class IdleGameArgumentsTests
{
    /// <summary>The two mod folders the line below names, in the order it names them.</summary>
    private static readonly string[] TwoMods = ["packs/first", "packs/second"];

    [Test]
    public void Parse_OfAnEmptyLine_PlaysTheDefaultGame()
    {
        var arguments = IdleGameArguments.Parse([], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments, Is.EqualTo(new IdleGameArguments(
                IdleGameArguments.DefaultTicks,
                IdleGameArguments.DefaultSeed)));
            Assert.That(
                arguments!.Width,
                Is.Null,
                "a line that named no size leaves the size to the player's own settings");
        });
    }

    [Test]
    public void Parse_OfEveryOption_ReadsThemAll()
    {
        var arguments = IdleGameArguments.Parse(
            [
                "--ticks", "3", "--seed", "7", "--size", "640x360", "--report", "run.json",
                "--saves", "slots", "--autosave-seconds", "30", "--save-slot", "2",
                "--load", "1", "--away-cap-seconds", "600", "--screen", "idle.screens:market",
                "--control", "runs", "--player-folder", "player", "--mod", "packs/first",
                "--mod", "packs/second", "--window",
            ],
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(
                arguments!.Mods,
                Is.EqualTo(TwoMods),
                "the mods are loaded in the order the line named them");
            Assert.That(
                arguments with { Mods = [] },
                Is.EqualTo(new IdleGameArguments(
                    3, 7, 640, 360, "run.json", "slots", 30, 2, 1, 600, "idle.screens:market", "runs",
                    "player", Window: true)));
        });
    }

    // The bug this catches: a line that names no mod carrying one anyway, which would load a pack over the
    // game that the player never asked for.
    [Test]
    public void Parse_OfALineThatNamesNoMod_LoadsNone()
    {
        var arguments = IdleGameArguments.Parse(["--ticks", "3"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Mods, Is.Empty);
        });
    }

    [TestCase("--ticks", "0")]
    [TestCase("--ticks", "-1")]
    [TestCase("--ticks", "two")]
    [TestCase("--seed", "-1")]
    [TestCase("--size", "640")]
    [TestCase("--size", "0x360")]
    [TestCase("--size", "99999x360")]
    [TestCase("--autosave-seconds", "-1")]
    [TestCase("--autosave-seconds", "90000")]
    [TestCase("--autosave-seconds", "often")]
    [TestCase("--save-slot", "4")]
    [TestCase("--save-slot", "-1")]
    [TestCase("--save-slot", "first")]
    [TestCase("--load", "4")]
    [TestCase("--load", "-1")]
    [TestCase("--load", "latest")]
    [TestCase("--away-cap-seconds", "-1")]
    [TestCase("--away-cap-seconds", "604801")]
    [TestCase("--away-cap-seconds", "overnight")]
    [TestCase("--screen", "workshops")]
    [TestCase("--screen", "idle.screens:")]
    [TestCase("--screen", ":workshops")]
    [TestCase("--colour", "red")]
    public void Parse_OfAValueARunDoesNotTake_NamesThatOptionAndTheUsage(string option, string value)
    {
        var arguments = IdleGameArguments.Parse([option, value], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(arguments, Is.Null);
            Assert.That(error, Does.Contain(option));
            Assert.That(error, Does.Contain(IdleGameArguments.Usage));
        });
    }

    /// <summary>
    /// The one option a run takes without a value: whether the window is shown. A player typing it sits down
    /// to play, so it names no value to go wrong.
    /// </summary>
    [Test]
    public void Parse_OfTheWindowFlag_AsksForAWindowAndTakesNoValue()
    {
        var arguments = IdleGameArguments.Parse(["--window", "--ticks", "3"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Window, Is.True);
            Assert.That(arguments.Ticks, Is.EqualTo(3), "the option after it was read as its value");
        });
    }

    /// <summary>Every run stays hidden unless the line asked for a window, which is what an agent's does.</summary>
    [Test]
    public void Parse_OfALineThatDoesNotAskForAWindow_LeavesItHidden()
    {
        var arguments = IdleGameArguments.Parse(["--ticks", "3"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Window, Is.False);
        });
    }

    [Test]
    public void Parse_OfAnOptionWithNoValue_SaysItNeedsOne()
    {
        var arguments = IdleGameArguments.Parse(["--ticks"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(arguments, Is.Null);
            Assert.That(error, Does.Contain("needs a value"));
        });
    }

    // Without this the next option would be read as the missing one's value, and a line that named no
    // number at all would be refused for the number it did not give.
    [Test]
    public void Parse_OfAnOptionFollowedByAnotherOption_SaysItNeedsAValue()
    {
        var arguments = IdleGameArguments.Parse(["--ticks", "--seed", "7"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(arguments, Is.Null);
            Assert.That(error, Does.Contain("needs a value"));
        });
    }
}
