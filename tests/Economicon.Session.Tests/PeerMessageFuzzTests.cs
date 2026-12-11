// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// Everything a peer sends a session is untrusted input (design section 8): bytes of no meaning, a command or
/// a turn with a bit flipped, with its end cut off, or with bytes added or lost. Whatever the bytes are, the
/// session reads them with the bounds-checked reader under its payload limit and either takes them or refuses
/// them with <see cref="ByteFormatException"/>: never another exception, and never a wait.
/// </summary>
/// <remarks>
/// A case writes one message for the tick the session has yet to run, damages it, sends it from the other peer
/// and polls the session. Any exception but <see cref="ByteFormatException"/> comes out of the sample as a
/// failure, and the test returning at all is the proof that no message hung the session: a refused message is
/// taken off the session, so the next case is read as the first was. One session takes every case, so the
/// case the sample prints is the message that was in flight and not on its own the whole of what made the
/// failure; the seed it prints beside it runs the same cases in the same order, which is what reproduces one.
/// </remarks>
public class PeerMessageFuzzTests
{
    // A few thousand messages inside the gate's second for a fast test.
    private const int FastCases = 2_000;

    // The full size the goal asks for: a hundred thousand messages, in the slow tier.
    private const int SlowCases = 100_000;

    private const int Slots = 2;

    // The shapes a case draws from: bytes of no meaning, a command message, a turn message.
    private const int RandomShape = 0;
    private const int CommandShape = 1;
    private const int Shapes = 3;

    private const int MostRandomBytes = 48;
    private const int MostRecords = 4;
    private const int MostSequences = 3;

    // Far enough either way to reach a tick already run, the tick waiting, the tick the turn delay points at
    // and ticks past anything a peer in lockstep could target.
    private const int EarliestTickOffset = -2;
    private const int FurthestTickOffset = 4;

    [Test]
    public void TryAdvance_AfterAPeerSentRandomAndDamagedMessages_RefusesEachAsABadMessageAndNothingElse() =>
        AssertEveryMessageIsReadOrRefusedAsABadMessage(FastCases);

    [Test]
    [Category("Slow")]
    public void TryAdvance_AfterAPeerSentManyRandomAndDamagedMessages_RefusesEachAsABadMessageAndNothingElse() =>
        AssertEveryMessageIsReadOrRefusedAsABadMessage(SlowCases);

    private static void AssertEveryMessageIsReadOrRefusedAsABadMessage(int cases)
    {
        using var host = new WorldHost();
        var network = Plays.Network(peerCount: 2);
        var session = Plays.Builder(host.Build(new OrdersModule()), network.PeerAt(0), Slots).Build();
        var peerOne = network.PeerAt(1);
        var refused = 0;
        var read = 0;

        Cases.Sample(
            plan =>
            {
                peerOne.Send(0, BytesOf(in plan, session.Tick));
                try
                {
                    session.TryAdvance();
                    read++;
                }
                catch (ByteFormatException)
                {
                    // The one refusal a message may raise. Anything else leaves the sample as a failure.
                    refused++;
                }
            },
            iter: cases,
            threads: 1,
            print: Text);

        Assert.Multiple(() =>
        {
            // Neither count is vacuous: bytes that read back and bytes that do not both happened. Of the
            // 100,000 slow cases, 98,090 were refused and 1,910 read whole, and of the 2,000 fast ones 1,918
            // and 82 (progress.md, T4), so a two hundredth is far enough under both to hold on every draw.
            Assert.That(refused, Is.GreaterThan(cases / 200));
            Assert.That(read, Is.GreaterThan(cases / 200));
        });
    }

    private static Gen<Case> Cases =>
        Gen.Select(
            Gen.Int[0, Shapes - 1],
            Gen.Int[EarliestTickOffset, FurthestTickOffset],
            Gen.Int[0, MostRecords],
            Gen.Int[0, Slots],
            Gen.Long[0, MostSequences],
            Gen.Byte.Array[1, MostRandomBytes],
            MessageDamage.Any,
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MessageDamage.MostBytesAddedOrLost],
            static (shape, tickOffset, records, slot, sequence, random, damage, where, with) =>
                new Case(shape, tickOffset, records, slot, sequence, random, damage, where, with));

    private static byte[] BytesOf(in Case plan, long tick) =>
        plan.Damage(Whole(in plan, tick), plan.Where, plan.With);

    // A whole message of the shape the case names, written to the documented layout and for the tick the
    // session has yet to run, so that the damage is what makes a message bad and not the tick it is for.
    private static byte[] Whole(in Case plan, long tick) =>
        plan.Shape switch
        {
            RandomShape => plan.RandomBytes,
            CommandShape => Plays.CommandMessage(
                Plays.PostType.Key, plan.PlayerSlot, tick + plan.TickOffset, plan.Sequence),
            _ => Plays.TurnMessage(tick + plan.TickOffset, RecordsOf(in plan)),
        };

    // The records of a turn: two to a player slot, with sequences that rise over the whole turn or stand
    // still over each pair, which the case's own sequence number decides by its parity. A turn whose records
    // rise is one a peer could have sent; a turn that lists one (slot, sequence) twice is not.
    private static (int Slot, long Sequence)[] RecordsOf(in Case plan)
    {
        var records = new (int Slot, long Sequence)[plan.RecordCount];
        var rises = (plan.Sequence & 1) == 0;
        for (var i = 0; i < records.Length; i++)
        {
            records[i] = ((plan.PlayerSlot + (i / 2)) % Slots, plan.Sequence + (rises ? i : 0));
        }

        return records;
    }

    private static string Text(Case plan) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"shape {plan.Shape}, tick offset {plan.TickOffset}, {plan.RecordCount} records, slot "
            + $"{plan.PlayerSlot}, sequence {plan.Sequence}, damaged at {plan.Where} with "
            + $"{Convert.ToHexString(plan.With)}, over {Convert.ToHexString(plan.RandomBytes)}");

    // What one case sends: the shape of the message, the numbers written into it, and the damage done to it
    // afterwards. The tick is the session's when the case runs, so a case says nothing about which tick it is.
    private readonly record struct Case(
        int Shape,
        int TickOffset,
        int RecordCount,
        int PlayerSlot,
        long Sequence,
        byte[] RandomBytes,
        MessageDamage.Damage Damage,
        int Where,
        byte[] With);
}
