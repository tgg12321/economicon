// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A command's payload is bytes from anyone: a player, a peer, an old command log, a save. Whatever they
/// are, the tick that applies the command either runs the action on an input the byte format read or rejects
/// the command with a reason, and never fails. Two worlds given the same bytes reach the same state, which
/// is what a replay of a command log depends on.
/// </summary>
/// <remarks>
/// A case submits one command of every command type of the world, with the same payload bytes, to two worlds
/// built alike, and compares what each tick did. The inputs are the bytes a writer gave with the damage a
/// file or a peer can do to them, and bytes of no meaning at all; a failure prints its bytes and the seed
/// that makes them again.
/// </remarks>
public class CommandPayloadFuzzTests
{
    // Five command types a case, so the fast tier's run submits a few thousand commands.
    private const int FastCases = 200;

    // The full size, in the slow tier: a quarter of a million commands through every type.
    private const int SlowCases = 50_000;

    // The latest ticks only: a case reads the hash of the tick it just ran and nothing older.
    private const int HashTicksKept = 16;

    private const int MostRandomBytes = 48;

    private const int MostBytesAddedOrLost = 4;

    private const int BitsInAByte = 8;

    // Bytes of no meaning read back as a payload only by chance, so they are one input in four and the rest
    // start from what a writer gave (work/m2-binary-format/progress.md, T4, found the same share).
    private const int RandomShare = 1;
    private const int WrittenShare = 3;

    private delegate byte[] Damage(byte[] bytes, int where, byte[] with);

    private static readonly Damage[] Damages = [FlipABit, CutShort, AddBytes, LoseBytes];

    private static readonly string[] Types =
    [
        PostingsModule.Post,
        PostingsModule.PostToAnEmptyRow,
        PostingsModule.PostToAnAccount,
        SignallingModule.Emit,
        Tunables.CommandType,
    ];

    [Test]
    public void Advance_WithRandomAndDamagedPayloadBytes_AppliesOrRejectsEachAndRunsTheSameTwice() =>
        AssertEveryCaseIsAppliedOrRejectedAlikeInTwoWorlds(FastCases);

    [Test]
    [Category("Slow")]
    public void Advance_WithManyRandomAndDamagedPayloadBytes_AppliesOrRejectsEachAndRunsTheSameTwice() =>
        AssertEveryCaseIsAppliedOrRejectedAlikeInTwoWorlds(SlowCases);

    private static void AssertEveryCaseIsAppliedOrRejectedAlikeInTwoWorlds(int cases)
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        var twinSeen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = HostFor();
        using var twinHost = HostFor();
        var world = Build(host, seen);
        var twin = Build(twinHost, twinSeen);
        var applied = 0;

        Payloads.Sample(
            payload =>
            {
                var tick = world.Tick;
                SubmitOneOfEachType(world, tick, payload);
                SubmitOneOfEachType(twin, tick, payload);
                world.Advance();
                twin.Advance();

                // Nothing was dropped: every command of the tick either ran its action or was rejected with
                // a reason, and the queue is empty again.
                var rejected = seen.Count;
                applied += Types.Length - rejected;
                Refuse(payload, rejected > Types.Length, "more commands were rejected than were submitted");
                Refuse(payload, world.QueuedCommandCount != 0, "the tick left a command queued");

                // The same bytes, the same tick: two worlds built alike must agree on every verdict and on
                // the state the accepted ones left.
                Refuse(payload, !seen.SequenceEqual(twinSeen), "the two worlds rejected different commands");
                Refuse(
                    payload,
                    world.FinalStateHash() != twin.FinalStateHash(),
                    "the two worlds reached different state");

                // Emptied, so a case compares its own tick's rejections and costs the same however many
                // ticks came before it.
                seen.Clear();
                twinSeen.Clear();
            },
            iter: cases,
            threads: 1,
            print: Hex);

        // Refusing at the first byte proves little about what comes after it. The payloads that read whole
        // still meet an action's own validation - a row the ledger has, a row nothing has posted to, the one
        // account, a tunable of that key and range - so about one command in ten applies (112 of 1,000 at
        // the fast size, 25,218 of 250,000 at the full one). A twenty-fifth is far enough under that to hold
        // on every draw.
        Assert.That(applied, Is.GreaterThan(cases * Types.Length / 25));
    }

    private static Gen<byte[]> Payloads =>
        Gen.Frequency((RandomShare, Gen.Byte.Array[0, MostRandomBytes]), (WrittenShare, Damaged));

    /// <summary>
    /// A payload a writer gave, with a bit flipped, its end cut off, bytes added, bytes lost, or none of
    /// these: the damage that turns bytes that read back into bytes that do not.
    /// </summary>
    private static Gen<byte[]> Damaged =>
        Gen.Select(
            Gen.OneOf(Written()),
            Gen.OneOf(Gen.Const<Damage>(static (bytes, _, _) => bytes), Gen.OneOf(Damages)),
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MostBytesAddedOrLost],
            static (bytes, damage, where, with) => damage(bytes, where, with));

    // One whole payload of each shape a command type of the world reads.
    private static byte[][] Written() =>
    [
        Commands.PayloadOf(new Posting(Row: 1, Amount: 3), Posting.Write),
        Commands.PayloadOf(new Posting(Row: 2, Amount: 4, Negated: true), Posting.Write),
        Commands.PayloadOf(SetTunable.Of(new NamespacedId(TunablesModule.Rate), 1L), SetTunable.Write),
        Commands.PayloadOf(
            SetTunable.Of(new NamespacedId(TunablesModule.Share), Fixed64.One), SetTunable.Write),
        NamedPostingBytes(PostingsModule.Account),
        NamedPostingBytes("a:petty-cash"),
    ];

    private static byte[] NamedPostingBytes(string account)
    {
        var writer = new ByteWriter(NamespacedId.MaxLength + sizeof(long) + sizeof(uint));
        writer.WriteNamespacedId(new NamespacedId(account));
        writer.WriteInt64(3);
        return writer.Written.ToArray();
    }

    // Room for every case's five commands at once, and for the longest payload a case can draw.
    private static WorldHost HostFor() =>
        new(
            hashTicks: HashTicksKept,
            commands: Types.Length,
            commandPayloadBytes: Types.Length * (NamespacedId.MaxLength + MostRandomBytes),
            commandPayloadByteLimit: NamespacedId.MaxLength + MostRandomBytes);

    private static World Build(WorldHost host, List<(long Tick, CommandRejected Rejection)> seen) =>
        host.Build(
        [
            new PostingsModule(),
            new SignalsModule("b:signals", static _ => []),
            new SignallingModule(),
            new TunablesModule(withASystem: false),
            new RejectionsModule(seen),
        ]);

    private static void SubmitOneOfEachType(World world, long tick, byte[] payload)
    {
        for (var sequence = 0; sequence < Types.Length; sequence++)
        {
            world.Submit(new Command(new NamespacedId(Types[sequence]), 0, tick, sequence, payload));
        }
    }

    // Thrown rather than asserted: an assertion would be recorded again for every smaller input the sample
    // tries on the way to the simplest one. What is thrown comes out of the sample with the bytes and the
    // seed that make the case again.
    private static void Refuse(byte[] payload, bool wrong, string what)
    {
        if (wrong)
        {
            throw new AssertionException(
                string.Create(CultureInfo.InvariantCulture, $"With {Hex(payload)}, {what}."));
        }
    }

    private static string Hex(byte[] bytes) =>
        string.Create(CultureInfo.InvariantCulture, $"{bytes.Length} bytes: {Convert.ToHexString(bytes)}");

    private static byte[] FlipABit(byte[] bytes, int where, byte[] with)
    {
        var at = where % bytes.Length;
        return [.. bytes[..at], (byte)(bytes[at] ^ (1 << (with[0] % BitsInAByte))), .. bytes[(at + 1)..]];
    }

    private static byte[] CutShort(byte[] bytes, int where, byte[] with) => bytes[..(where % bytes.Length)];

    private static byte[] AddBytes(byte[] bytes, int where, byte[] with)
    {
        var at = where % (bytes.Length + 1);
        return [.. bytes[..at], .. with, .. bytes[at..]];
    }

    private static byte[] LoseBytes(byte[] bytes, int where, byte[] with)
    {
        var at = where % bytes.Length;
        return [.. bytes[..at], .. bytes[int.Min(at + with.Length, bytes.Length)..]];
    }
}
