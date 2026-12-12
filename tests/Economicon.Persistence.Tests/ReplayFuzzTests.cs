// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A replay off a disk is untrusted input: bytes of no meaning, or a replay with a bit flipped, its end cut
/// off, or bytes added or lost. Whatever the bytes are, reading it either gives the run back or refuses it
/// with <see cref="ByteFormatException"/>: never another exception, and never a hang.
/// </summary>
/// <remarks>
/// A case takes one of the recorded runs <see cref="Replays.Shapes"/> holds, damages it, and reads it to its
/// end under the limits a game would pass. Any exception but <see cref="ByteFormatException"/> comes out of
/// the sample as a failure, and the test returning at all is the proof that no replay hung the reader.
/// </remarks>
public class ReplayFuzzTests
{
    // A few thousand replays inside the gate's second for a fast test.
    private const int FastCases = 2_000;

    // The full size the goal asks for: a hundred thousand replays, in the slow tier.
    private const int SlowCases = 100_000;

    private const int MostRandomBytes = 64;

    // Bytes of no meaning hardly ever open as a replay, so they are one case in four and the rest start from
    // a replay a run could have left behind.
    private const int RandomShare = 1;
    private const int ReplayShare = 3;

    [Test]
    public void ReadingARandomOrDamagedReplay_RefusesItAsABadReplayAndNothingElse() =>
        AssertEveryReplayIsReadOrRefusedAsABadReplay(FastCases);

    [Test]
    [Category("Slow")]
    public void ReadingManyRandomOrDamagedReplays_RefusesEachAsABadReplayAndNothingElse() =>
        AssertEveryReplayIsReadOrRefusedAsABadReplay(SlowCases);

    private static void AssertEveryReplayIsReadOrRefusedAsABadReplay(int cases)
    {
        var refused = 0;
        var read = 0;

        Cases.Sample(
            bytes =>
            {
                try
                {
                    _ = Replays.ReadFrom(bytes);
                    read++;
                }
                catch (ByteFormatException)
                {
                    // The one refusal a replay may raise. Anything else leaves the sample as a failure.
                    refused++;
                }
            },
            iter: cases,
            threads: 1,
            print: static bytes => string.Create(
                CultureInfo.InvariantCulture,
                $"{bytes.Length} bytes: {Convert.ToHexString(bytes)}"));

        Assert.Multiple(() =>
        {
            // Every case is accounted for, so the number the goal asks for is the number really read.
            Assert.That(read + refused, Is.EqualTo(cases));

            // Neither count is vacuous: bytes that read back and bytes that do not both happened.
            Assert.That(refused, Is.GreaterThan(cases / 50));
            Assert.That(read, Is.GreaterThan(cases / 50));
        });
    }

    private static Gen<byte[]> Cases =>
        Gen.Frequency(
            (RandomShare, Gen.Byte.Array[0, MostRandomBytes]),
            (ReplayShare, DamagedReplays));

    private static Gen<byte[]> DamagedReplays =>
        Gen.Select(
            Gen.Int[0, Replays.Shapes.Length - 1],
            MessageDamage.Any,
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MessageDamage.MostBytesAddedOrLost],
            static (shape, damage, where, with) => damage(Replays.Shapes[shape], where, with));
}
