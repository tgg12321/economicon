// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// A failed run's bundle read back (design section 9): which run failed and how, its replay, the world as it
/// was the tick before the failure, the last of its log and its hash trail. What
/// <see cref="FailureBundleWriter"/> wrote, this reads.
/// </summary>
/// <remarks>
/// A bundle is a file out of a bug report, so it is untrusted input: every number is read with
/// <see cref="ByteReader"/>, every size is judged against the caller's <see cref="FailureBundleReadLimits"/>
/// and against the bytes really there, and a bundle that says anything else - the wrong four opening bytes, a
/// version this build does not read, a chunk cut short - is a <see cref="ByteFormatException"/> and never
/// another exception. A chunk of a kind this build does not know is stepped over, so a later build may add
/// one without raising the format version.
/// </remarks>
public sealed partial class FailureBundle
{
    // The bytes one read of the input asks for while the bundle is copied in, the size a stream copies in by
    // default (System.IO.Stream.CopyTo).
    private const int CopyChunkBytes = 81920;

    private readonly byte[] _replay;
    private readonly string[] _logLines;
    private readonly ReplayCheckpoint[] _hashTrail;

    private FailureBundle(
        int version,
        int simulationVersion,
        string runId,
        string scenario,
        BundledFailure failure,
        int checkInterval,
        long ticksRun,
        byte[] replay,
        SavedWorld? snapshot,
        string[] logLines,
        long logLineTotal,
        ReplayCheckpoint[] hashTrail,
        ReplayDifference? difference)
    {
        Version = version;
        SimulationVersion = simulationVersion;
        RunId = runId;
        Scenario = scenario;
        Failure = failure;
        CheckInterval = checkInterval;
        TicksRun = ticksRun;
        _replay = replay;
        Snapshot = snapshot;
        _logLines = logLines;
        LogLineTotal = logLineTotal;
        _hashTrail = hashTrail;
        Difference = difference;
    }

    /// <summary>The version of the layout the bundle was written in.</summary>
    public int Version { get; }

    /// <summary>The engine behaviour the run was recorded on.</summary>
    public int SimulationVersion { get; }

    /// <summary>The run's ID, which is the name of the folder it wrote.</summary>
    public string RunId { get; }

    /// <summary>The scenario the run played.</summary>
    public string Scenario { get; }

    /// <summary>The failure the bundle was written for.</summary>
    public BundledFailure Failure { get; }

    /// <summary>
    /// How often the run checked its world's rules: 0 where it checked none, n where it checked every nth
    /// tick. A replay does not record it, so a playback given another interval breaks a rule on another tick
    /// or on none.
    /// </summary>
    public int CheckInterval { get; }

    /// <summary>
    /// How many ticks the run played, the last of them the tick the failure is at.
    /// </summary>
    public long TicksRun { get; }

    /// <summary>
    /// The run's replay, byte for byte the file it wrote: hand it to <see cref="Replay.ReadFrom"/> to run the
    /// failure again.
    /// </summary>
    public ReadOnlyMemory<byte> Replay => _replay;

    /// <summary>
    /// The world as it was at the tick before the failure; null for a bundle written without one.
    /// </summary>
    public SavedWorld? Snapshot { get; }

    /// <summary>The last lines of the run's log, in the order the run wrote them.</summary>
    public IReadOnlyList<string> LogLines => _logLines;

    /// <summary>How many lines the run's log held in all, of which <see cref="LogLines"/> carries the last.</summary>
    public long LogLineTotal { get; }

    /// <summary>The tick and state hash of every checkpoint the run recorded, in tick order.</summary>
    public IReadOnlyList<ReplayCheckpoint> HashTrail => _hashTrail;

    /// <summary>
    /// Where re-simulating the run parted from it, for a bundle whose snapshot is of a world the run never
    /// reached; null where the re-simulation matched the run.
    /// </summary>
    public ReplayDifference? Difference { get; }

    /// <summary>
    /// Reads the whole of <paramref name="input"/> as a failure bundle, within <paramref name="limits"/>.
    /// </summary>
    /// <param name="input">The bundle's bytes, read to their end.</param>
    /// <param name="limits">What this caller's bundle may not exceed.</param>
    /// <exception cref="ByteFormatException">
    /// <paramref name="input"/> is not a bundle this build reads, or passes one of <paramref name="limits"/>.
    /// </exception>
    public static FailureBundle ReadFrom(Stream input, FailureBundleReadLimits limits)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(limits);
        using var whole = WholeOf(input, limits.MaxBundleBytes);
        return Read(whole.GetBuffer().AsSpan(0, (int)whole.Length), limits);
    }

    /// <summary>
    /// Whether <paramref name="input"/> starts with a failure bundle's opening bytes, which tells a bundle
    /// from a replay before either is read. The stream is left where it was.
    /// </summary>
    /// <param name="input">A seekable stream, at the byte the file starts at.</param>
    /// <returns>True where a bundle's opening bytes are there, false for anything else, a short file too.</returns>
    public static bool IsABundle(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var start = input.Position;
        Span<byte> opening = stackalloc byte[FailureBundleFormat.Magic.Length];
        var read = input.ReadAtLeast(opening, opening.Length, throwOnEndOfStream: false);
        input.Position = start;
        return read == opening.Length && opening.SequenceEqual(FailureBundleFormat.Magic);
    }

    /// <summary>
    /// Refuses a bundle recorded on engine behaviour this build does not have, as a replay of one is refused
    /// (design section 6). Reading such a bundle is allowed, so a bug report from another build can still be
    /// looked at; playing it back is not, because the failure it records is another engine's.
    /// </summary>
    /// <exception cref="ReplayRecordedElsewhereException">
    /// The bundle records an engine version other than this build's.
    /// </exception>
    public void RefuseUnlessRecordedHere()
    {
        if (SimulationVersion != EngineInfo.SimulationVersion)
        {
            throw ReplayRecordedElsewhereException.OfTheEngineVersion(
                SimulationVersion, EngineInfo.SimulationVersion);
        }
    }
}
