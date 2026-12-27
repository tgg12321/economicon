// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// The command line of a soak: which seeds it plays, how long for, and with which of the game's bots. A line
/// that asks for something the soak does not take is refused with the part that was wrong, because a nightly
/// job that mistyped a range must not quietly play a different soak from the one it meant.
/// </summary>
[TestFixture]
internal sealed class SoakArgumentsTests
{
    [Test]
    public void Parse_GivenNoOptions_PlaysTheNightlySoak()
    {
        var arguments = SoakArguments.Parse([], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments, Is.Not.Null);
            Assert.That(arguments!.FirstSeed, Is.EqualTo(SoakArguments.FirstSeedOfTheNightly));
            Assert.That(arguments.LastSeed, Is.EqualTo(SoakArguments.LastSeedOfTheNightly));
            Assert.That(arguments.Seeds, Is.EqualTo(SoakArguments.SeedsOfTheNightly));
            Assert.That(arguments.Ticks, Is.EqualTo(SoakArguments.TicksOfTheNightly));
            Assert.That(arguments.Bots, Is.EqualTo(SoakBots.All));
            Assert.That(arguments.Mods, Is.Empty, "a line naming no mod asked for packs over the game's own");
        });
    }

    [Test]
    public void Parse_GivenASeedRange_PlaysEverySeedFromTheFirstToTheLast()
    {
        var arguments = SoakArguments.Parse(["--seeds", "4-7"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.FirstSeed, Is.EqualTo(4UL));
            Assert.That(arguments.LastSeed, Is.EqualTo(7UL));
            Assert.That(arguments.Seeds, Is.EqualTo(4));
        });
    }

    [Test]
    public void Parse_GivenOneSeed_PlaysThatSeedAlone()
    {
        var arguments = SoakArguments.Parse(["--seeds", "777"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.FirstSeed, Is.EqualTo(777UL));
            Assert.That(arguments.LastSeed, Is.EqualTo(777UL));
            Assert.That(arguments.Seeds, Is.EqualTo(1));
        });
    }

    [Test]
    public void Parse_GivenTheLargestSeedThereIs_TakesIt()
    {
        var arguments = SoakArguments.Parse(["--seeds", "18446744073709551615"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.FirstSeed, Is.EqualTo(ulong.MaxValue));
        });
    }

    [Test]
    public void Parse_GivenTicks_PlaysThatMany()
    {
        var arguments = SoakArguments.Parse(["--ticks", "250"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Ticks, Is.EqualTo(250L));
        });
    }

    [Test]
    public void Parse_GivenOneBot_PlaysEverySeedWithThatBotAlone()
    {
        var arguments = SoakArguments.Parse(["--bots", "greedy"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Bots, Is.EqualTo(new[] { SoakBots.Greedy }));
        });
    }

    [Test]
    public void Parse_GivenBothBotsInEitherOrder_PlaysThemInTheOrderTheLineNamed()
    {
        var arguments = SoakArguments.Parse(["--bots", "random,greedy"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Bots, Is.EqualTo(new[] { SoakBots.Random, SoakBots.Greedy }));
        });
    }

    [TestCase("--seeds", "7-4", TestName = "Parse_GivenARangeThatEndsBeforeItStarts_IsRefused")]
    [TestCase("--seeds", "-4", TestName = "Parse_GivenARangeWithNoFirstSeed_IsRefused")]
    [TestCase("--seeds", "4-", TestName = "Parse_GivenARangeWithNoLastSeed_IsRefused")]
    [TestCase("--seeds", "4-5-6", TestName = "Parse_GivenARangeOfThreeSeeds_IsRefused")]
    [TestCase("--seeds", "0-18446744073709551615", TestName = "Parse_GivenMoreSeedsThanASoakPlays_IsRefused")]
    [TestCase("--ticks", "0", TestName = "Parse_GivenNoTicksToPlay_IsRefused")]
    [TestCase("--ticks", "-1", TestName = "Parse_GivenFewerThanNoTicks_IsRefused")]
    [TestCase("--bots", "clever", TestName = "Parse_GivenABotTheGameDoesNotShip_IsRefused")]
    [TestCase("--bots", "", TestName = "Parse_GivenNoBotAtAll_IsRefused")]
    [TestCase("--bots", "greedy,greedy", TestName = "Parse_GivenOneBotTwice_IsRefused")]
    [TestCase("--mod", "no-pack-of-this-name", TestName = "Parse_GivenAPackFolderThatIsNotThere_IsRefused")]
    [TestCase("--soak", "1", TestName = "Parse_GivenAnOptionASoakDoesNotTake_IsRefused")]
    public void Parse_GivenALineThatIsWrong_IsRefusedWithThePartThatWasWrong(string option, string value)
    {
        var arguments = SoakArguments.Parse([option, value], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(arguments, Is.Null);
            Assert.That(error, Does.Contain(option).And.Contain(SoakArguments.Usage));
        });
    }

    [Test]
    public void Parse_GivenAnOptionWithNoValue_SaysItNeedsOne()
    {
        var arguments = SoakArguments.Parse(["--ticks"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(arguments, Is.Null);
            Assert.That(error, Does.Contain("--ticks").And.Contain("needs a value"));
        });
    }
}
