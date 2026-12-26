// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// The short version of the nightly soak: the same sixteen seeds, the same two bots and the same command,
/// over a small fraction of the ticks. It runs with the slow tests, so the gate catches a soak that stopped
/// working - a bot that no longer plays, a world that no longer builds, a report that lost a figure - on the
/// pull request rather than overnight.
/// </summary>
[TestFixture]
[Category("Slow")]
internal sealed class ShortSoakTests
{
    /// <summary>
    /// How many ticks of each seed the short version plays: a two-hundredth of the nightly's million, which
    /// is long enough for the greedy bot to start the run over several times and short enough that all
    /// thirty-two passes of it are seconds of a Debug build.
    /// </summary>
    private const long Ticks = SoakArguments.TicksOfTheNightly / 200;

    [Test]
    public void TheNightlySoakOverAFractionOfItsTicks_PlaysEverySeedWithBothBots_AndBreaksNoRule()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run(
            ["--ticks", Ticks.ToString(CultureInfo.InvariantCulture)], output, error);

        var report = JsonDocument.Parse(output.ToString()).RootElement;
        var rows = report.GetProperty("seeds").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0), error.ToString());
            Assert.That(report.GetProperty("broke").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("firstSeed").GetUInt64(), Is.EqualTo(SoakArguments.FirstSeedOfTheNightly));
            Assert.That(report.GetProperty("lastSeed").GetUInt64(), Is.EqualTo(SoakArguments.LastSeedOfTheNightly));
            Assert.That(rows, Has.Length.EqualTo(SoakArguments.SeedsOfTheNightly * SoakBots.All.Length));
            Assert.That(
                rows.Select(row => row.GetProperty("ticksPlayed").GetInt64()),
                Has.All.EqualTo(Ticks),
                "a seed stopped before it had played the ticks it was asked for");
            Assert.That(
                rows.Select(row => row.GetProperty("invariantChecks").GetInt64()),
                Has.All.EqualTo(Ticks),
                "a seed's rules were not checked on every tick");
            Assert.That(
                rows.Select(row => row.GetProperty("finalStateHash").GetString()),
                Is.Unique,
                "two passes of the soak ended on one state, so a seed or a bot changed nothing");
        });
    }

    [Test]
    public void TheShortSoak_PlaysTheGreedyBotFarEnoughToStartOver_AndTheRandomBotFarEnoughToBeRefused()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Program.Run(["--ticks", Ticks.ToString(CultureInfo.InvariantCulture)], output, error);

        var rows = JsonDocument.Parse(output.ToString()).RootElement.GetProperty("seeds").EnumerateArray()
            .ToLookup(row => row.GetProperty("bot").GetString(), StringComparer.Ordinal);
        Assert.Multiple(() =>
        {
            Assert.That(
                rows[SoakBots.Greedy].Select(row => row.GetProperty("restarts").GetInt64()),
                Has.All.Positive,
                "a seed the greedy bot played never started over");
            Assert.That(
                rows[SoakBots.Greedy].Select(row => row.GetProperty("peakCoins").GetInt64()),
                Has.All.Positive,
                "a seed the greedy bot played earned nothing");
            Assert.That(
                rows[SoakBots.Random].Select(row => row.GetProperty("commandsRefused").GetInt64()),
                Has.All.Positive,
                "a seed the random bot played was refused nothing");
        });
    }
}
