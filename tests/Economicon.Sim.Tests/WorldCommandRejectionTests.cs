// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A command is validated when it applies, against the state the tick's earlier commands left, and never at
/// submission: every machine then decides the same way whenever the command arrived (design section 4.7). A
/// command its action refuses, and one the engine itself refuses, changes nothing and is reported by its
/// reason.
/// </summary>
public class WorldCommandRejectionTests
{
    private const string CommandStep = "engine:apply-commands";
    private const string AbsentType = "a:absent";

    // Three hash ticks of the world's two stores: the ledger and the world's own store of its entity IDs.
    private const int ThreeTicksOfTrail = 3 * 2;

    // The commands of the flooded tick below, and the lines its log has room for: the smallest numbers that
    // tell a limited log from an unlimited one, with lines both written and dropped.
    private const int RejectedCommands = 5;
    private const int LinesPerTick = 2;

    private static readonly byte[] NotAPosting = [1, 2, 3];

    /// <summary>
    /// The verdict is the state's, not the command's: the same two commands, in the same apply order, leave
    /// the second accepted when it applies to an untouched row and rejected when the first reached that row.
    /// The bug this catches is validation run at submission, where the order the host happened to submit in
    /// would decide.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Advance_WithACommandTheEarlierCommandOfItsTickRefuses_RejectsItWhateverTheSubmissionOrder(
        bool theEmptyRowFirst)
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);

        if (theEmptyRowFirst)
        {
            Commands.PostToAnEmptyRow(world, tick: 0, slot: 0, sequence: 1, row: 0, amount: 7);
            Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 5);
        }
        else
        {
            Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 5);
            Commands.PostToAnEmptyRow(world, tick: 0, slot: 0, sequence: 1, row: 0, amount: 7);
        }

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(postings.Values, Is.EqualTo(new long[] { 5, 0, 0, 0 }));
            Assert.That(ReasonsOf(host), Is.EqualTo(new[] { EmptyRowPostingAction.RowNotEmpty }));
        });
    }

    // The other half of the same verdict: with nothing before it in the tick, the row is empty and the
    // command applies. Without it the test above would pass against an action that refuses everything.
    [Test]
    public void Advance_WithACommandNoEarlierCommandOfItsTickRefuses_AppliesIt()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        Commands.PostToAnEmptyRow(world, tick: 0, slot: 0, sequence: 1, row: 0, amount: 7);

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(postings.Values, Is.EqualTo(new long[] { 7, 0, 0, 0 }));
            Assert.That(ReasonsOf(host), Is.Empty);
        });
    }

    /// <summary>
    /// A rejected command is a no-op, and a no-op is what two machines have to agree on: the world that was
    /// asked and the world that never was leave the same trail, store hash by store hash. The rejected
    /// command is one whose apply step would write the row it names, so a verdict the step read and then
    /// ignored would show in the hashes.
    /// </summary>
    [Test]
    public void Advance_WithACommandItsActionRefuses_LeavesTheTrailOfAWorldThatNeverReceivedIt()
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        var twin = twinHost.Build([new PostingsModule()]);
        Commands.Post(world, tick: 1, slot: 0, sequence: 0, row: 0, amount: 5);
        Commands.PostToAnEmptyRow(world, tick: 1, slot: 0, sequence: 1, row: 0, amount: 7);
        Commands.Post(twin, tick: 1, slot: 0, sequence: 0, row: 0, amount: 5);

        Trail.AdvanceTicks(world, ticks: 3);
        Trail.AdvanceTicks(twin, ticks: 3);

        Assert.Multiple(() =>
        {
            Assert.That(postings.Values, Is.EqualTo(new long[] { 5, 0, 0, 0 }));
            Assert.That(Trail.EntriesOf(world), Has.Length.EqualTo(ThreeTicksOfTrail));
            Assert.That(Trail.EntriesOf(world), Is.EqualTo(Trail.EntriesOf(twin)));
            Assert.That(ReasonsOf(host), Is.EqualTo(new[] { EmptyRowPostingAction.RowNotEmpty }));
        });
    }

    // An amount that is not a digit is the other action's own refusal, and its apply step would change the
    // row too: a rejection of either action's leaves the world as it was.
    [Test]
    public void Advance_WithACommandOfAnAmountItsActionRefuses_ChangesNoStore()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 7);
        Commands.Post(world, tick: 0, slot: 0, sequence: 1, row: 0, amount: -2);

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(postings.Values, Is.EqualTo(new long[] { 7, 0, 0, 0 }));
            Assert.That(ReasonsOf(host), Is.EqualTo(new[] { PostingAction.AmountNotPositive }));
        });
    }

    // A peer or an old command log may name a type this world's modules do not have. Untrusted input is
    // rejected, never thrown on: the tick goes on and the world is unchanged.
    [Test]
    public void Advance_WithACommandOfATypeNoModuleRegistered_RejectsItForTheEnginesOwnReason()
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        var twin = twinHost.Build([new PostingsModule()]);
        world.Submit(new Command(new NamespacedId(AbsentType), playerSlot: 2, targetTick: 0, sequence: 5, NotAPosting));

        Trail.AdvanceTicks(world, ticks: 3);
        Trail.AdvanceTicks(twin, ticks: 3);

        Assert.Multiple(() =>
        {
            Assert.That(postings.Values, Is.All.Zero);
            Assert.That(Trail.EntriesOf(world), Is.EqualTo(Trail.EntriesOf(twin)));
            Assert.That(ReasonsOf(host), Is.EqualTo(new[] { CommandRejections.NoSuchCommandType }));
        });
    }

    [Test]
    public void Advance_WithACommandWhosePayloadItsTypeCannotRead_RejectsItForTheEnginesOwnReason()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        world.Submit(new Command(
            new NamespacedId(PostingsModule.Post), playerSlot: 0, targetTick: 0, sequence: 0, NotAPosting));

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(postings.Values, Is.All.Zero);
            Assert.That(ReasonsOf(host), Is.EqualTo(new[] { CommandRejections.UnreadablePayload }));
        });
    }

    /// <summary>
    /// What an agent reads for a refused command, with no window and no debugger: one line carrying the tick
    /// it was refused in, the step that refused it, its type, its player slot, its sequence and the reason.
    /// </summary>
    [Test]
    public void Advance_WithARejectedCommand_WritesOneLineNamingTheTickTheStepAndTheCommand()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        Commands.Post(world, tick: 1, slot: 3, sequence: 4, row: 0, amount: 0);

        world.Advance();
        world.Advance();

        var lines = host.Lines();
        Assert.That(lines, Has.One.Items);
        using var line = JsonDocument.Parse(lines[0]);
        Assert.Multiple(() =>
        {
            Assert.That(line.RootElement.GetProperty("tick").GetInt64(), Is.EqualTo(1));
            Assert.That(line.RootElement.GetProperty("system").GetString(), Is.EqualTo(CommandStep));
            Assert.That(line.RootElement.GetProperty("message").GetString(), Is.EqualTo(
                $"Rejected command '{PostingsModule.Post}' from player slot 3 with sequence 4: "
                + PostingAction.AmountNotPositive));
        });
    }

    /// <summary>
    /// How many commands a tick applied and how many it rejected, on the world's own metrics, sampled the
    /// way the world samples everything else: at the end of each tick.
    /// </summary>
    [Test]
    public void Advance_WithCommandsAppliedAndRejected_SamplesHowManyOfEachTheTickHad()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 1);
        Commands.Post(world, tick: 0, slot: 0, sequence: 1, row: 0, amount: 2);
        Commands.Post(world, tick: 0, slot: 0, sequence: 2, row: 0, amount: 0);
        Commands.Post(world, tick: 2, slot: 0, sequence: 0, row: 1, amount: 0);

        Trail.AdvanceTicks(world, ticks: 3);

        Assert.Multiple(() =>
        {
            Assert.That(Commands.SamplesOf(host, Commands.AppliedSeries), Is.EqualTo(new long[] { 2, 0, 0 }));
            Assert.That(Commands.SamplesOf(host, Commands.RejectedSeries), Is.EqualTo(new long[] { 1, 0, 1 }));
        });
    }

    /// <summary>
    /// A tick of a thousand commands can refuse hundreds of them, so the rejection lines are a tick-path log
    /// like any other and are held to the limit the world's log was built with (the limit m1-jobs ships; this
    /// engine step adds none of its own). The lines over it are dropped and counted, by the log and by the
    /// step's own metric series, so an agent reading a flooded tick still learns how many were refused.
    /// </summary>
    [Test]
    public void Advance_WithMoreRejectedCommandsThanItsLogAllowsALine_CountsTheLinesOverTheLimitInsteadOfWritingThem()
    {
        using var host = new WorldHost(logLinesPerTick: LinesPerTick);
        var world = host.Build([new PostingsModule()]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 0);
        Commands.Post(world, tick: 0, slot: 0, sequence: 1, row: 0, amount: 0);
        Commands.Post(world, tick: 0, slot: 0, sequence: 2, row: 0, amount: 0);
        Commands.Post(world, tick: 0, slot: 0, sequence: 3, row: 0, amount: 0);
        Commands.Post(world, tick: 0, slot: 0, sequence: 4, row: 0, amount: 0);

        // The second tick closes the first, which is when the log says how many lines that tick dropped.
        world.Advance();
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(host.Log.LinesWritten, Is.EqualTo(LinesPerTick));
            Assert.That(host.Log.LinesDropped, Is.EqualTo(RejectedCommands - LinesPerTick));
            Assert.That(ReasonsOf(host)[..LinesPerTick], Is.All.EqualTo(PostingAction.AmountNotPositive));
            Assert.That(
                host.Lines()[LinesPerTick],
                Does.Contain($"Lines dropped over the limit of {LinesPerTick} a tick: "
                    + (RejectedCommands - LinesPerTick)));
            Assert.That(Commands.SamplesOf(host, Commands.RejectedSeries)[0], Is.EqualTo(RejectedCommands));
        });
    }

    // The reason on each rejection line, in the order the lines were written.
    private static string[] ReasonsOf(WorldHost host)
    {
        var lines = host.Lines();
        var reasons = new string[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            using var line = JsonDocument.Parse(lines[i]);
            var message = line.RootElement.GetProperty("message").GetString()!;
            reasons[i] = message[(message.LastIndexOf(": ", StringComparison.Ordinal) + 2)..];
        }

        return reasons;
    }
}
