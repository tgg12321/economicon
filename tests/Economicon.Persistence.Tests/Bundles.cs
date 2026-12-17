// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What the failure-bundle tests share: the run a bundle is written for, the bytes of one, and where a
/// bundle's own head fields sit so a test can change one and see it refused.
/// </summary>
/// <remarks>
/// The offsets are written out by hand rather than taken from the writer, so a change to the documented
/// layout fails a test rather than hiding behind it.
/// </remarks>
internal static class Bundles
{
    /// <summary>Which byte of a bundle says what version of the layout it is written in.</summary>
    internal const int VersionAt = 4;

    /// <summary>
    /// Which bytes say what engine behaviour the run was recorded on: the four right after the layout
    /// version, which is where a refusal reads them from.
    /// </summary>
    internal const int SimulationVersionAt = VersionAt + sizeof(byte);

    /// <summary>The kind byte a chunk of the run's own replay carries, the first chunk a bundle holds.</summary>
    internal const byte ReplayChunkKind = 1;

    /// <summary>The run every bundle these tests write is of.</summary>
    internal const string RunId = "20261214-120000-abcdef";
    internal const string Scenario = "a-failing-scenario";

    /// <summary>How many lines the run's log held in all, of which the bundle carries the last three.</summary>
    internal const long LogLineTotal = 912;

    // How the run checked its rules and how far it got: both travel in the bundle, because a replay records
    // neither, and a playback that checks on other ticks than the run did fails somewhere else or nowhere.
    internal const int CheckInterval = 7;
    internal const int TicksRun = 2;

    internal static readonly string[] LogLines =
    [
        """{"tick":0,"message":"opened"}""",
        """{"tick":1,"message":"posted"}""",
        """{"tick":2,"message":"broke"}""",
    ];

    internal static readonly ReplayCheckpoint[] HashTrail =
    [
        new(0, 0x1111_1111_1111_1111),
        new(1, 0x2222_2222_2222_2222),
        new(2, 0x3333_3333_3333_3333),
    ];

    /// <summary>The failure every bundle these tests write was written for.</summary>
    internal static readonly BundledFailure BrokenRule = new(
        "invariant", Tick: 2, "a:never-negative", "a:ledger", "a:trade", "row 0 holds -1");

    /// <summary>
    /// Where the first chunk starts, which is where the head ends: added up from the layout rather than
    /// taken from the writer, so a field added to the head fails a test rather than moving this quietly.
    /// </summary>
    internal static readonly int FirstChunkAt =
        SimulationVersionAt
        + sizeof(uint)
        + TextBytes(RunId)
        + TextBytes(Scenario)
        + TextBytes(BrokenRule.Kind)
        + sizeof(long)
        + TextBytes(BrokenRule.Rule)
        + TextBytes(BrokenRule.Source)
        + TextBytes(BrokenRule.Module)
        + TextBytes(BrokenRule.Message)
        + sizeof(long)
        + sizeof(int)
        + sizeof(long);

    /// <summary>The bytes of a bundle of that run, carrying <paramref name="replay"/>.</summary>
    internal static byte[] BytesOf(
        byte[] replay, WorldSnapshot? snapshot = null, ReplayDifference? difference = null) =>
        BytesOf(BrokenRule, TicksRun, replay, snapshot, difference);

    /// <summary>
    /// The bytes of a bundle whose head says <paramref name="failure"/> and <paramref name="ticksRun"/>,
    /// which a test of the head's own consistency sets to numbers that disagree.
    /// </summary>
    internal static byte[] BytesOf(
        BundledFailure failure,
        long ticksRun,
        byte[] replay,
        WorldSnapshot? snapshot = null,
        ReplayDifference? difference = null)
    {
        using var into = new MemoryStream();
        using var from = new MemoryStream(replay, writable: false);
        FailureBundleWriter.Write(
            into,
            new FailureBundleContents
            {
                RunId = RunId,
                Scenario = Scenario,
                Failure = failure,
                CheckInterval = CheckInterval,
                TicksRun = ticksRun,
                Replay = from,
                Snapshot = snapshot,
                LogLines = LogLines,
                LogLineTotal = LogLineTotal,
                HashTrail = HashTrail,
                Difference = difference,
            });
        return into.ToArray();
    }

    /// <summary>Reads <paramref name="bytes"/> back under the limits a caller passes.</summary>
    internal static FailureBundle ReadBack(byte[] bytes, FailureBundleReadLimits? limits = null)
    {
        using var from = new MemoryStream(bytes, writable: false);
        return FailureBundle.ReadFrom(from, limits ?? new FailureBundleReadLimits());
    }

    /// <summary>The same bytes with the 32-bit number at <paramref name="offset"/> set to something else.</summary>
    internal static byte[] WithTheNumberAt(byte[] bytes, int offset, uint value)
    {
        var changed = bytes.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(changed.AsSpan(offset), value);
        return changed;
    }

    // A text field is a count of bytes and that many bytes of UTF-8.
    private static int TextBytes(string text) => sizeof(uint) + Encoding.UTF8.GetByteCount(text);
}
