// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A failure bundle out of a bug report with a bit flipped, its end cut off, or bytes added or lost, and
/// bytes of no meaning at all. Whatever the bytes are, reading one gives the bundle back or refuses it with
/// <see cref="ByteFormatException"/>: never another exception, and never a read that does not end.
/// </summary>
/// <remarks>
/// A case takes one of the bundle shapes below, damages it, and reads it to its end under a caller's limits.
/// Any exception but <see cref="ByteFormatException"/> comes out of the sample as a failure, and the test
/// returning at all is the proof that no bundle hung the reader.
/// </remarks>
public class FailureBundleFuzzTests
{
    // A few thousand bundles inside the gate's second for a fast test.
    private const int FastCases = 2_000;

    // The full size the goal asks for: a hundred thousand bundles, in the slow tier.
    private const int SlowCases = 100_000;

    private const int MostRandomBytes = 64;

    // Bytes of no meaning never get past the opening four, so they are one case in four and the rest start
    // from a bundle a failed run could have left behind.
    private const int RandomShare = 1;
    private const int BundleShare = 3;

    /// <summary>
    /// The shapes a damaged case starts from: a bundle of a run alone, and one carrying the world of the
    /// tick before the failure and the difference a re-simulation found, so those chunks are damaged too.
    /// </summary>
    private static readonly byte[][] Shapes = ShapesOfABundle();

    [Test]
    public void ReadingARandomOrDamagedBundle_RefusesItAsABadBundleAndNothingElse() =>
        AssertEveryBundleIsReadOrRefusedAsABadBundle(FastCases);

    [Test]
    [Category("Slow")]
    public void ReadingManyRandomOrDamagedBundles_RefusesEachAsABadBundleAndNothingElse() =>
        AssertEveryBundleIsReadOrRefusedAsABadBundle(SlowCases);

    private static void AssertEveryBundleIsReadOrRefusedAsABadBundle(int cases)
    {
        var refused = 0;
        var read = 0;

        Cases.Sample(
            bytes =>
            {
                try
                {
                    _ = Bundles.ReadBack(bytes);
                    read++;
                }
                catch (ByteFormatException)
                {
                    // The one refusal a bundle may raise. Anything else leaves the sample as a failure.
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
            (BundleShare, DamagedBundles));

    private static Gen<byte[]> DamagedBundles =>
        Gen.Select(
            Gen.Int[0, Shapes.Length - 1],
            MessageDamage.Any,
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MessageDamage.MostBytesAddedOrLost],
            static (shape, damage, where, with) => damage(Shapes[shape], where, with));

    private static byte[][] ShapesOfABundle()
    {
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        return
        [
            Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2)),
            Bundles.BytesOf(
                RecordedRuns.BytesOf(ticks: 2),
                WorldSnapshot.Of(world),
                new ReplayDifference(1, Recorded: 7, Played: 9)),
        ];
    }
}
