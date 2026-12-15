// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A failure bundle arrives in a bug report, so it is untrusted input (design section 8): whatever its bytes
/// are, reading one gives the bundle back or refuses it with <see cref="ByteFormatException"/>, naming what
/// was wrong, and never takes room by what the bytes claim rather than by the limits its caller passed.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class FailureBundleRefusalTests
{
    /// <summary>A length no chunk of a bundle this small can really carry.</summary>
    private const uint MoreBytesThanAnyBundleHas = 0x7FFF_FFFF;

    /// <summary>A tick no run these tests record ever reaches.</summary>
    private const long ATickFarPastAnyRun = 200_000;

    /// <summary>A layout version this build does not read.</summary>
    private const uint AVersionFromTheFuture = 2;

    /// <summary>
    /// What reading a bundle whose first chunk claims two gigabytes may allocate. It is set by the file's own
    /// bytes and not by the claim: the reader holds the file (tens of kilobytes) and refuses the chunk
    /// without making room for it, so the rest is the refusal's exception, message and stack trace.
    /// </summary>
    private const int BytesARefusedChunkMayAllocate = 256 * 1024;

    [Test]
    public void ReadFrom_OfBytesThatAreNotABundle_IsRefusedSayingWhatABundleOpensWith()
    {
        var refusal = Assert.Throws<ByteFormatException>(
            () => Bundles.ReadBack([(byte)'E', (byte)'B', (byte)'A', (byte)'D', 1, 2, 3, 4]));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("45424144"));
            Assert.That(refusal.Message, Does.Contain(Convert.ToHexString("EBUN"u8)));
        });
    }

    [Test]
    public void ReadFrom_OfABundleOfAnotherLayoutVersion_IsRefusedNamingBothVersions()
    {
        var bytes = Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2));
        bytes[Bundles.VersionAt] = (byte)AVersionFromTheFuture;

        var refusal = Assert.Throws<ByteFormatException>(() => Bundles.ReadBack(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("version 2"));
            Assert.That(refusal.Message, Does.Contain("version 1"));
        });
    }

    [TestCase(1)]
    [TestCase(4)]
    [TestCase(16)]
    [TestCase(64)]
    [TestCase(256)]
    public void ReadFrom_OfABundleCutShort_IsRefusedSayingWhatRanOut(int kept)
    {
        var bytes = Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2));

        var refusal = Assert.Throws<ByteFormatException>(() => Bundles.ReadBack(bytes[..kept]));

        Assert.That(refusal!.Message, Is.Not.Empty);
    }

    [Test]
    public void ReadFrom_OfABundleOverTheCallersLimit_IsRefusedNamingTheLimit()
    {
        var bytes = Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2));
        var limits = new FailureBundleReadLimits { MaxBundleBytes = bytes.Length - 1 };

        var refusal = Assert.Throws<ByteFormatException>(() => Bundles.ReadBack(bytes, limits));

        Assert.That(refusal!.Message, Does.Contain((bytes.Length - 1).ToString(CultureInfo.InvariantCulture)));
    }

    [Test]
    public void ReadFrom_OfABundleWhoseWorldIsLargerThanTheCallerReads_IsRefused()
    {
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        var bytes = Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2), WorldSnapshot.Of(world));
        var limits = new FailureBundleReadLimits { MaxSnapshotBytes = 1 };

        var refusal = Assert.Throws<ByteFormatException>(() => Bundles.ReadBack(bytes, limits));

        Assert.That(refusal!.Message, Is.Not.Empty);
    }

    [Test]
    public void ReadFrom_OfABundleWhoseChunkClaimsMoreBytesThanItHas_RefusesItWithoutMakingRoomForIt()
    {
        var whole = Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2));

        // The head ends where the helper says it does, so the length changed below is a chunk's own.
        Assert.That(whole[Bundles.FirstChunkAt], Is.EqualTo(Bundles.ReplayChunkKind));

        var bytes = Bundles.WithTheNumberAt(
            whole, Bundles.FirstChunkAt + sizeof(byte), MoreBytesThanAnyBundleHas);
        var refused = false;

        var allocated = Allocation.Measure(
            warmUpRuns: 1,
            measuredRuns: 1,
            run =>
            {
                try
                {
                    _ = Bundles.ReadBack(bytes);
                }
                catch (ByteFormatException)
                {
                    refused = true;
                }
            });

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.True);
            Assert.That(allocated, Is.LessThan(BytesARefusedChunkMayAllocate));
        });
    }

    [Test]
    public void IsABundle_OfTheBytesOfABundle_IsTrueAndLeavesTheStreamWhereItWas()
    {
        using var bytes = new MemoryStream(Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2)), writable: false);

        var answer = FailureBundle.IsABundle(bytes);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.True);
            Assert.That(bytes.Position, Is.Zero);
        });
    }

    [TestCase(new byte[] { (byte)'R', (byte)'P', (byte)'L', (byte)'Y' })]
    [TestCase(new byte[] { (byte)'E', (byte)'B' })]
    [TestCase(new byte[0])]
    public void IsABundle_OfBytesThatAreNotOnesStart_IsFalse(byte[] opening)
    {
        using var bytes = new MemoryStream(opening, writable: false);

        Assert.That(FailureBundle.IsABundle(bytes), Is.False);
    }

    [Test]
    public void RefuseUnlessRecordedHere_OfABundleOfAnotherEngineVersion_SaysBothVersions()
    {
        var elsewhere = EngineInfo.SimulationVersion + 1;
        var bundle = Bundles.ReadBack(
            Bundles.WithTheNumberAt(
                Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2)),
                Bundles.SimulationVersionAt,
                (uint)elsewhere));

        var refusal = Assert.Throws<ReplayRecordedElsewhereException>(bundle.RefuseUnlessRecordedHere);

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.What, Is.EqualTo("engine version"));
            Assert.That(refusal.Recorded, Is.EqualTo(elsewhere.ToString(CultureInfo.InvariantCulture)));
            Assert.That(
                refusal.Here, Is.EqualTo(EngineInfo.SimulationVersion.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void ReadFrom_OfABundleWhoseFailureTickIsNegative_IsRefusedNamingTheFieldAndTheNumber()
    {
        var bytes = Bundles.BytesOf(
            Bundles.BrokenRule with { Tick = -1 }, Bundles.TicksRun, RecordedRuns.BytesOf(ticks: 2));

        var refusal = Assert.Throws<ByteFormatException>(() => Bundles.ReadBack(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.What, Is.EqualTo("failure tick"));
            Assert.That(refusal.Message, Does.Contain("-1"));
        });
    }

    [Test]
    public void ReadFrom_OfABundleWhoseTicksRunIsNegative_IsRefusedNamingTheFieldAndTheNumber()
    {
        var bytes = Bundles.BytesOf(Bundles.BrokenRule, ticksRun: -1, RecordedRuns.BytesOf(ticks: 2));

        var refusal = Assert.Throws<ByteFormatException>(() => Bundles.ReadBack(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.What, Is.EqualTo("ticks run"));
            Assert.That(refusal.Message, Does.Contain("-1"));
        });
    }

    [Test]
    public void ReadFrom_OfABundleWhoseFailureIsPastTheTicksTheRunRan_IsRefusedNamingBothNumbers()
    {
        var bytes = Bundles.BytesOf(
            Bundles.BrokenRule with { Kind = BundledFailure.FailedClaim, Tick = ATickFarPastAnyRun },
            Bundles.TicksRun,
            RecordedRuns.BytesOf(ticks: 2));

        var refusal = Assert.Throws<ByteFormatException>(() => Bundles.ReadBack(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.What, Is.EqualTo("failure tick"));
            Assert.That(
                refusal.Message,
                Does.Contain(ATickFarPastAnyRun.ToString(CultureInfo.InvariantCulture)));
            Assert.That(
                refusal.Message, Does.Contain(Bundles.TicksRun.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [TestCase(BundledFailure.BrokenRule)]
    [TestCase(BundledFailure.EngineError)]
    public void ReadFrom_OfABundleWhoseRunCarriedOnPastTheFailingTick_IsRefusedNamingBothNumbers(string kind)
    {
        // A broken rule and an engine error stop the tick they happen in, so the run goes no further: a head
        // saying the run ran on is about some other run than the one it carries.
        var bytes = Bundles.BytesOf(
            Bundles.BrokenRule with { Kind = kind, Tick = Bundles.TicksRun - 1 },
            Bundles.TicksRun,
            RecordedRuns.BytesOf(ticks: 2));

        var refusal = Assert.Throws<ByteFormatException>(() => Bundles.ReadBack(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.What, Is.EqualTo("failure tick"));
            Assert.That(refusal.Message, Does.Contain(kind));
            Assert.That(
                refusal.Message, Does.Contain((Bundles.TicksRun - 1).ToString(CultureInfo.InvariantCulture)));
            Assert.That(
                refusal.Message, Does.Contain(Bundles.TicksRun.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void ReadFrom_OfABundleOfAClaimOnAnEarlierTickThanTheRunsLast_ReadsItBack()
    {
        // A run whose rules all held plays every tick it was given, so the claim it failed is on an earlier
        // tick than the last one. Only a claim may be: the other kinds stop the run.
        var bytes = Bundles.BytesOf(
            Bundles.BrokenRule with { Kind = BundledFailure.FailedClaim, Tick = 0 },
            Bundles.TicksRun,
            RecordedRuns.BytesOf(ticks: 2));

        var bundle = Bundles.ReadBack(bytes);

        Assert.Multiple(() =>
        {
            Assert.That(bundle.Failure.Tick, Is.Zero);
            Assert.That(bundle.TicksRun, Is.EqualTo(Bundles.TicksRun));
        });
    }

    [Test]
    public void RefuseUnlessRecordedHere_OfABundleRecordedOnThisBuild_LetsItThrough()
    {
        var bundle = Bundles.ReadBack(Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2)));

        Assert.DoesNotThrow(bundle.RefuseUnlessRecordedHere);
    }
}
