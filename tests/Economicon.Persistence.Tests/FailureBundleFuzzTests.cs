// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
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
[NonParallelizable]
public class FailureBundleFuzzTests
{
    // A few thousand bundles inside the gate's second for a fast test.
    private const int FastCases = 2_000;

    // The full size the goal asks for: a hundred thousand bundles, in the slow tier.
    private const int SlowCases = 100_000;

    private const int MostRandomBytes = 64;

    // Heads are built one by one rather than damaged, so a thousand of them is a second of the gate at most.
    private const int HeadCases = 1_000;

    // Heads whose numbers land where the rules divide, against heads from the whole range a number can hold.
    private const int AroundTheRunShare = 1;
    private const int AnyNumberShare = 1;

    /// <summary>
    /// The longest reading a two-tick bundle may take. A read that refuses the head simulates nothing and a
    /// read that accepts it copies a few hundred bytes, so both are microseconds; a reader that played the
    /// ticks a forged head names would take hours. Wide enough to hold while the owner games on the machine.
    /// </summary>
    private static readonly TimeSpan LongestAReadMayTake = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The most one such read may allocate once the read path is warm. Reading a two-tick bundle of these
    /// shapes measured 2,064 to 2,448 bytes over a thousand cases, refusals and all, on the owner's PC; a
    /// reader that reserved room for a number out of the head would allocate in gigabytes.
    /// </summary>
    private const long MostBytesAReadMayAllocate = 8 * 1024;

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

    [Test]
    public void ReadingABundleWhoseHeadsNumbersDisagree_RefusesItWithoutReadingTheRunItCarries()
    {
        var replay = RecordedRuns.BytesOf(ticks: 2);
        WarmTheReadPath(replay);
        var refused = 0;
        var read = 0;
        var longestRead = TimeSpan.Zero;
        var mostAllocated = 0L;

        HeadNumbers.Sample(
            head =>
            {
                var (kind, tick, ticksRun) = head;
                var bytes = Bundles.BytesOf(Bundles.BrokenRule with { Kind = kind, Tick = tick }, ticksRun, replay);

                var readWhole = false;
                var took = TimeSpan.Zero;

                // A reading over the bound is taken again before it is believed, for the reason
                // Fuzzing.BytesOneReadAllocates gives: a trimmed pool charges a read the rent for a copy
                // chunk the read before it had given back.
                var allocated = Fuzzing.BytesOneReadAllocates(
                    MostBytesAReadMayAllocate,
                    () =>
                    {
                        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                        var started = Stopwatch.GetTimestamp();
                        try
                        {
                            _ = Bundles.ReadBack(bytes);
                            readWhole = true;
                        }
                        catch (ByteFormatException)
                        {
                            readWhole = false;
                        }

                        took = Stopwatch.GetElapsedTime(started);
                        return GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
                    });

                read += readWhole ? 1 : 0;
                refused += readWhole ? 0 : 1;
                longestRead = took > longestRead ? took : longestRead;
                mostAllocated = long.Max(mostAllocated, allocated);
            },
            iter: HeadCases,
            threads: 1,
            print: static head => string.Create(
                CultureInfo.InvariantCulture,
                $"kind '{head.Kind}' at tick {head.Tick} of a run of {head.TicksRun} ticks"));

        Assert.Multiple(() =>
        {
            // Every case is accounted for: a head either describes a run the bundle could carry or it does not.
            Assert.That(read + refused, Is.EqualTo(HeadCases));

            // Neither count is vacuous: heads that agree with the run and heads that do not both happened.
            Assert.That(refused, Is.GreaterThan(HeadCases / 50));
            Assert.That(read, Is.GreaterThan(HeadCases / 50));

            Assert.That(
                longestRead,
                Is.LessThan(LongestAReadMayTake),
                "a head is refused before a tick is simulated");
            Assert.That(
                mostAllocated,
                Is.LessThan(MostBytesAReadMayAllocate),
                "no number in a head makes a reader reserve room for it");
        });
    }

    // The first read of a process pays for the read path itself: 134,080 bytes against the 2,448 of every
    // later read, measured on the owner's PC. Both a bundle that reads back and one that is refused, so the
    // allocation a case is held to is the reading alone.
    private static void WarmTheReadPath(byte[] replay)
    {
        _ = Bundles.ReadBack(Bundles.BytesOf(replay));
        Assert.Throws<ByteFormatException>(
            () => Bundles.ReadBack(
                Bundles.BytesOf(Bundles.BrokenRule with { Tick = -1 }, Bundles.TicksRun, replay)));
    }

    private static Gen<(string Kind, long Tick, long TicksRun)> HeadNumbers =>
        Gen.Select(
            Gen.OneOf(
                Gen.Const(BundledFailure.BrokenRule),
                Gen.Const(BundledFailure.FailedClaim),
                Gen.Const(BundledFailure.EngineError)),
            ANumberInAHead,
            ANumberInAHead,
            static (kind, tick, ticksRun) => (kind, tick, ticksRun));

    // Numbers around the two ticks the carried replay recorded, where the rules the reader holds to divide
    // the heads that describe that run from the heads that do not, mixed with numbers from the whole range
    // a head can hold, where a reader that believed them would simulate until the sun goes out.
    private static Gen<long> ANumberInAHead =>
        Gen.Frequency((AroundTheRunShare, Gen.Long[-2, 4]), (AnyNumberShare, Gen.Long));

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
