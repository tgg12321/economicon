// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// One pass of the soak command, driven as a nightly job drives it. What a pass has to say about each seed is
/// everything a reader needs to tell a run that played from one that stopped early: the figures it reached,
/// how often its rules were checked, the state it ended on, and the rule it broke where it broke one.
/// </summary>
[TestFixture]
internal sealed class SoakPassTests
{
    /// <summary>
    /// Short enough for the fast tier and long enough that the greedy bot starts the run over, which is what
    /// shows a pass played the game rather than ticking an empty world.
    /// </summary>
    private const int Ticks = 500;

    [Test]
    public void Run_GivenASeedRangeAndBothBots_ReportsARowForEverySeedAndBot()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run(["--seeds", "1-2", "--ticks", "500"], output, error);

        var report = JsonDocument.Parse(output.ToString()).RootElement;
        var rows = report.GetProperty("seeds").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0), error.ToString());
            Assert.That(error.ToString(), Is.Empty);
            Assert.That(report.GetProperty("firstSeed").GetUInt64(), Is.EqualTo(1UL));
            Assert.That(report.GetProperty("lastSeed").GetUInt64(), Is.EqualTo(2UL));
            Assert.That(report.GetProperty("ticks").GetInt64(), Is.EqualTo(Ticks));
            Assert.That(report.GetProperty("broke").GetInt32(), Is.Zero);
            Assert.That(rows, Has.Length.EqualTo(4));
            Assert.That(
                rows.Select(row => (row.GetProperty("seed").GetUInt64(), row.GetProperty("bot").GetString())),
                Is.EqualTo(new[] { (1UL, "greedy"), (2UL, "greedy"), (1UL, "random"), (2UL, "random") }));
        });
    }

    [Test]
    public void Run_GivenASeedTheGreedyBotPlays_ReportsWhatThatRunCameTo()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Program.Run(["--seeds", "1", "--ticks", "500", "--bots", "greedy"], output, error);

        var row = JsonDocument.Parse(output.ToString()).RootElement.GetProperty("seeds")[0];
        Assert.Multiple(() =>
        {
            Assert.That(row.GetProperty("ticksPlayed").GetInt64(), Is.EqualTo(Ticks));
            Assert.That(row.GetProperty("invariantChecks").GetInt64(), Is.EqualTo(Ticks), "the rules were not checked every tick");
            Assert.That(row.GetProperty("restarts").GetInt64(), Is.Positive, "the greedy bot never started over");
            Assert.That(row.GetProperty("peakCoins").GetInt64(), Is.Positive, "the run earned nothing");
            Assert.That(row.GetProperty("peakStock").GetInt64(), Is.Positive, "the run made nothing");
            Assert.That(row.GetProperty("finalStateHash").GetString(), Has.Length.EqualTo(16));
            Assert.That(row.GetProperty("brokenRule").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Run_GivenASeedTheRandomBotPlays_ReportsTheCommandsTheGameRefused()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Program.Run(["--seeds", "1", "--ticks", "500", "--bots", "random"], output, error);

        var row = JsonDocument.Parse(output.ToString()).RootElement.GetProperty("seeds")[0];
        Assert.That(row.GetProperty("commandsRefused").GetInt64(), Is.Positive, "the random bot was refused nothing");
    }

    [Test]
    public void Run_GivenTwoPassesOfOneSeed_EndOnOneState()
    {
        using var first = new StringWriter();
        using var second = new StringWriter();
        using var error = new StringWriter();

        Program.Run(["--seeds", "7", "--ticks", "500"], first, error);
        Program.Run(["--seeds", "7", "--ticks", "500"], second, error);

        Assert.That(second.ToString(), Is.EqualTo(first.ToString()));
    }

    [Test]
    public void Run_GivenASeedWhoseWorldBreaksARule_NamesTheSeedTheTickAndTheRule_AndPlaysEverySeedAfterIt()
    {
        const ulong Planted = 2;
        const long BrokenAt = 3;
        using var output = new StringWriter();
        using var error = new StringWriter();
        IModule[] modules = [new IdleModule(), new BreaksOnOneSeedModule(Planted, BrokenAt)];

        var exit = Program.Run(["--seeds", "1-3", "--ticks", "500", "--bots", "greedy"], output, error, modules);

        var report = JsonDocument.Parse(output.ToString()).RootElement;
        var rows = report.GetProperty("seeds").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1), "a soak that found a broken rule passed");
            Assert.That(report.GetProperty("broke").GetInt32(), Is.EqualTo(1));
            Assert.That(rows, Has.Length.EqualTo(3), "the soak stopped at the seed that broke");
            Assert.That(rows[1].GetProperty("seed").GetUInt64(), Is.EqualTo(Planted));
            Assert.That(rows[1].GetProperty("ticksPlayed").GetInt64(), Is.EqualTo(BrokenAt));
            Assert.That(rows[1].GetProperty("brokenRule").GetProperty("invariant").GetString(), Is.EqualTo(BreaksOnOneSeedModule.RuleId));
            Assert.That(rows[1].GetProperty("brokenRule").GetProperty("tick").GetInt64(), Is.EqualTo(BrokenAt));
            Assert.That(rows[1].GetProperty("brokenRule").GetProperty("message").GetString(), Does.Contain(BreaksOnOneSeedModule.RuleBroken));
            Assert.That(rows[0].GetProperty("brokenRule").ValueKind, Is.EqualTo(JsonValueKind.Null), "the seed before the planted one did not play");
            Assert.That(rows[2].GetProperty("brokenRule").ValueKind, Is.EqualTo(JsonValueKind.Null), "the seed after the planted one did not play");
            Assert.That(rows[2].GetProperty("ticksPlayed").GetInt64(), Is.EqualTo(Ticks), "the seed after the planted one was cut short");
            Assert.That(error.ToString(), Does.Contain("Seed 2").And.Contain("tick 3").And.Contain(BreaksOnOneSeedModule.RuleId));
        });
    }
}
