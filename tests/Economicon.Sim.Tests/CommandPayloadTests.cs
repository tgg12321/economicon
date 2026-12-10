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
