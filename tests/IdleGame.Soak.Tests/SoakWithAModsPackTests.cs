// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// A soak played over a mod's packs. The soak is what says the game holds together over a long run, so a
/// modder has to be able to point it at a pack and read the same report: a soak only the base game can reach
/// says nothing about the game people actually play. The folders are named as the game's own program names
/// them, so a pack soaked here is a pack played there.
/// </summary>
[TestFixture]
internal sealed partial class SoakWithAModsPackTests
{
    /// <summary>
    /// How many ticks each seed here is played for: long enough for the greedy bot to start the run over,
    /// which is what shows the game was played and not just ticked.
    /// </summary>
    private const string Ticks = "500";

    /// <summary>The seed both the modded and the unmodded pass play, so only the packs differ.</summary>
    private const string Seed = "0";

    [Test]
    public void Run_GivenTheDataModsPack_PlaysADifferentGameFromTheSameSeedUnmodded_AndNeitherBreaksARule()
    {
        using var unmodded = new StringWriter();
        using var modded = new StringWriter();
        using var error = new StringWriter();

        var plain = Program.Run(TheGreedyBotOnOneSeed(), unmodded, error);
        var withTheMod = Program.Run([.. TheGreedyBotOnOneSeed(), "--mod", TheDataModsPack], modded, error);

        Assert.Multiple(() =>
        {
            Assert.That(plain, Is.EqualTo(0), error.ToString());
            Assert.That(withTheMod, Is.EqualTo(0), error.ToString());
            Assert.That(Broke(unmodded), Is.Zero, "the unmodded pass broke a rule");
            Assert.That(Broke(modded), Is.Zero, "the pass over the mod's pack broke a rule");
            Assert.That(
                FinalStateHashOf(modded),
                Is.Not.EqualTo(FinalStateHashOf(unmodded)),
                "the mod's pack changed nothing about the game the soak played");
        });
    }

    [Test]
    public void Run_GivenAPackFolderThatIsNotThere_IsRefusedWithThatFolder_AndPlaysNothing()
    {
        var missing = Path.Combine(TheDataMod, "no-pack-of-this-name");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run([.. TheGreedyBotOnOneSeed(), "--mod", missing], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2));
            Assert.That(error.ToString(), Does.Contain("--mod").And.Contain(missing));
            Assert.That(output.ToString(), Is.Empty, "a soak that was refused wrote a report");
        });
    }

    [Test]
    public void Run_GivenTheModOptionWithNothingAfterIt_SaysItNeedsAValue_AndPlaysNothing()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run([.. TheGreedyBotOnOneSeed(), "--mod"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2));
            Assert.That(error.ToString(), Does.Contain("--mod").And.Contain("needs a value"));
            Assert.That(output.ToString(), Is.Empty, "a soak that was refused wrote a report");
        });
    }

    [Test]
    public void Parse_GivenTwoModPackFolders_LoadsThemInTheOrderTheLineNamedThem()
    {
        var arguments = SoakArguments.Parse(
            ["--mod", TheDataModsPack, "--mod", TheDataModsScreens], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Mods, Is.EqualTo(new[] { TheDataModsPack, TheDataModsScreens }));
        });
    }

    private static string[] TheGreedyBotOnOneSeed() =>
        ["--seeds", Seed, "--ticks", Ticks, "--bots", SoakBots.Greedy];

    private static int Broke(StringWriter report) =>
        JsonDocument.Parse(report.ToString()).RootElement.GetProperty("broke").GetInt32();

    private static string? FinalStateHashOf(StringWriter report) =>
        JsonDocument.Parse(report.ToString()).RootElement
            .GetProperty("seeds")[0].GetProperty("finalStateHash").GetString();
}
