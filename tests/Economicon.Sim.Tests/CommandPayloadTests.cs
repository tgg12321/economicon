// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A command's payload is untrusted input: it reaches a world from a player, a peer, an old command log or a
/// save, so bytes that are not the action's input are rejected with the engine's own reason and change
/// nothing, never leaving the tick as an exception. Every case here is one the engine's byte format refuses
/// when the command applies: the bytes are cut short, more follow the value than it is, a value is one no
/// writer produces, or an ID does not follow the ID rule.
/// </summary>
public class CommandPayloadTests
{
    private static readonly byte[] NotAPosting = [1, 2, 3];

    [Test]
    public void Advance_WithAPayloadCutShortOfItsLastByte_RejectsItAndChangesNothing()
    {
        var whole = Commands.PayloadOf(new Posting(Row: 0, Amount: 1), Posting.Write);

        AssertIsRejectedForTheEnginesUnreadablePayload(PostingsModule.Post, whole[..^1]);
    }

    /// <summary>
    /// Bytes after the value are refused rather than ignored: a payload has one byte form, so what is read
    /// back and what was sent are the same question, and a peer cannot hide anything behind a command.
    /// </summary>
    [Test]
    public void Advance_WithAPayloadThatHasAByteAfterTheValue_RejectsItAndChangesNothing()
    {
        var whole = Commands.PayloadOf(new Posting(Row: 0, Amount: 1), Posting.Write);

        AssertIsRejectedForTheEnginesUnreadablePayload(PostingsModule.Post, [.. whole, 0]);
    }

    /// <summary>
    /// A value of the right length whose bytes no writer would produce: the flag byte of a posting is 0 or 1,
    /// and the format's generated reader refuses every other byte.
    /// </summary>
    [Test]
    public void Advance_WithAPayloadWhoseFlagByteIsNeitherZeroNorOne_RejectsItAndChangesNothing()
    {
        var whole = Commands.PayloadOf(new Posting(Row: 0, Amount: 1), Posting.Write);
        whole[^1] = 2;

        AssertIsRejectedForTheEnginesUnreadablePayload(PostingsModule.Post, whole);
    }

    /// <summary>A posting the flag of which says to take the amount out again rather than put it in.</summary>
    [Test]
    public void Advance_WithANegatedPosting_TakesTheAmountOutOfTheRow()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);

        world.Submit(new Command(
            new NamespacedId(PostingsModule.Post),
            playerSlot: 0,
            targetTick: 0,
            sequence: 0,
            Commands.PayloadOf(new Posting(Row: 0, Amount: 7, Negated: true), Posting.Write)));
        world.Advance();

        Assert.That(postings.Values[0], Is.EqualTo(-7));
    }

    /// <summary>
    /// A payload whose wire form names something by its ID: the text where the ID is must follow the ID
    /// rule, and text that does not is refused where it is read, before the action sees anything.
    /// </summary>
    [Test]
    public void Advance_WithAPayloadWhoseAccountIsNotAnId_RejectsItAndChangesNothing()
    {
        AssertIsRejectedForTheEnginesUnreadablePayload(
            PostingsModule.PostToAnAccount, NamedPostingPayload("Not An Account"u8, amount: 5));
    }

    [Test]
    public void Advance_WithAPayloadWhoseAccountIsCutShortOfItsText_RejectsItAndChangesNothing()
    {
        var whole = NamedPostingPayload("a:main"u8, amount: 5);

        AssertIsRejectedForTheEnginesUnreadablePayload(PostingsModule.PostToAnAccount, whole[..^1]);
    }

    /// <summary>The ID a payload names an account by reaches the action as the account it named.</summary>
    [Test]
    public void Advance_WithANamedPostingOfTheAccountTheModuleKeeps_PostsItsAmount()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);

        world.Submit(new Command(
            new NamespacedId(PostingsModule.PostToAnAccount),
            playerSlot: 0,
            targetTick: 0,
            sequence: 0,
            NamedPostingPayload("a:main"u8, amount: 5)));
        world.Advance();

        Assert.That(postings.Values[0], Is.EqualTo(5));
    }

    /// <summary>
    /// An account the module does not keep is the action's own rejection, not unreadable bytes: the ID read
    /// back whole and the verdict was the action's.
    /// </summary>
    [Test]
    public void Advance_WithANamedPostingOfAnotherAccount_RejectsItForTheActionsOwnReason()
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings, new RejectionsModule(seen)]);

        world.Submit(new Command(
            new NamespacedId(PostingsModule.PostToAnAccount),
            playerSlot: 0,
            targetTick: 0,
            sequence: 0,
            NamedPostingPayload("a:petty-cash"u8, amount: 5)));
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(
                seen.ConvertAll(static entry => entry.Rejection.ReasonKey),
                Is.EqualTo(new[] { new NamespacedId(NamedPostingAction.NoSuchAccount).Key }));
            Assert.That(postings.Values, Is.All.Zero);
        });
    }

    /// <summary>
    /// The same question a tick asks of a payload, asked before the run starts: a host that writes commands
    /// of its own - a scenario file's scripted ones - refuses the file rather than letting a run reject
    /// every command of it (work/m2-play-sessions/goal.md, Scripted commands). The bug this catches is a
    /// check that disagrees with what the tick would do.
    /// </summary>
    [Test]
    public void CommandPayloadReads_OfTheBytesOfItsTypesInput_IsTrue()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);

        Assert.That(
            world.CommandPayloadReads(
                new NamespacedId(PostingsModule.Post),
                Commands.PayloadOf(new Posting(Row: 0, Amount: 1), Posting.Write)),
            Is.True);
    }

    [Test]
    public void CommandPayloadReads_OfBytesCutShortOfTheInput_IsFalse()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        var whole = Commands.PayloadOf(new Posting(Row: 0, Amount: 1), Posting.Write);

        Assert.That(
            world.CommandPayloadReads(new NamespacedId(PostingsModule.Post), whole.AsSpan()[..^1]),
            Is.False);
    }

    // A type no module of the world registered has no input to read bytes as, which is a question about the
    // world and not about the bytes: the caller asks what command types the world has first.
    [Test]
    public void CommandPayloadReads_OfATypeNoModuleRegistered_Throws()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);

        Assert.Throws<ArgumentException>(
            () => world.CommandPayloadReads(new NamespacedId("a:absent"), NotAPosting));
    }

    // A named posting as a peer, an old command log or a save hands it in: the account's text with its
    // length in front, as the format writes an ID, then the amount. Written here rather than through
    // WriteNamespacedId so that a test can put text in that is not an ID at all.
    private static byte[] NamedPostingPayload(ReadOnlySpan<byte> account, long amount)
    {
        var writer = new ByteWriter(NamespacedId.MaxLength + sizeof(long) + sizeof(uint));
        writer.WriteBlock(account);
        writer.WriteInt64(amount);
        return writer.Written.ToArray();
    }

    private static void AssertIsRejectedForTheEnginesUnreadablePayload(string commandType, byte[] payload)
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings, new RejectionsModule(seen)]);

        world.Submit(new Command(
            new NamespacedId(commandType), playerSlot: 0, targetTick: 0, sequence: 0, payload));
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(
                seen.ConvertAll(static entry => entry.Rejection.ReasonKey),
                Is.EqualTo(new[] { new NamespacedId(CommandRejections.UnreadablePayload).Key }));
            Assert.That(postings.Values, Is.All.Zero);
        });
    }
}
