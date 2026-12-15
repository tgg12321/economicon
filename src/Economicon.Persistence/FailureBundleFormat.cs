// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The layout of a failure bundle, <c>failure.ebun</c> (design section 9, documented in
/// <c>docs/formats/failure-bundle-file.md</c>): a head that says which run failed and how, then chunks
/// carrying the run's replay, the snapshot of the tick before the failure, the last of its log and its hash
/// trail, to the end of the file.
/// </summary>
/// <remarks>
/// <code>
/// head, once, identity first so a refusal needs only the first bytes:
///   "EBUN"                         the four opening bytes
///   u8    format version           this layout's own version
///   u32   simulation version       the engine behaviour the run was recorded on
///   u32 + bytes                    the run's ID, the name of the folder it wrote
///   u32 + bytes                    the scenario the run played
///   u32 + bytes                    what kind of failure this bundle was written for
///   i64   tick                     the tick the failure happened in
///   u32 + bytes                    the rule, assertion or system that failed
///   u32 + bytes                    where it was registered
///   u32 + bytes                    the module it belongs to
///   u32 + bytes                    what it said
///   i64   log lines in all         how many lines the run's log held, of which this bundle carries the last
///   i32   check interval           how often the run checked its rules: 0 never, n every nth tick
///   i64   ticks run                how many ticks the run played, the last of them the one that failed
///
/// then chunks to the end of the file, each:
///   u8    kind
///   u32 + bytes                    the chunk's bytes
///
/// a replay chunk carries a stretch of the run's own replay file; the replay chunks joined in the order they
/// appear are that file, byte for byte. A snapshot chunk carries a stretch of the world snapshot of the tick
/// before the failure, written the way a save writes one, so the snapshot chunks joined in order are the
/// bytes a saved world reads from. A log chunk carries one line of the run's log as a u32 and that many
/// bytes, without its newline, in the order the run wrote them. A checkpoint chunk carries one i64 tick and the u64 state hash the run
/// recorded for it, in tick order. A difference chunk, written only when re-simulating the run did not
/// reproduce it, carries the i64 tick they parted at and the two u64 hashes, the run's then the
/// re-simulation's.
/// </code>
/// A chunk says how long it is before it says anything else, so a reader can step over a kind it does not
/// know: a later build may add a kind without raising the format version, and only a change that breaks a
/// reader of this version raises it.
/// </remarks>
internal static class FailureBundleFormat
{
    /// <summary>The version of this layout, raised when a change breaks a reader of the version before.</summary>
    internal const int Version = 1;

    /// <summary>A chunk of the run's own replay file.</summary>
    internal const byte ReplayChunk = 1;

    /// <summary>A chunk of the bytes of the snapshot of the tick before the failure.</summary>
    internal const byte SnapshotChunk = 2;

    /// <summary>One line of the run's log, without its newline.</summary>
    internal const byte LogLineChunk = 3;

    /// <summary>A chunk of one tick and the state hash the run recorded for it.</summary>
    internal const byte CheckpointChunk = 4;

    /// <summary>A chunk of the tick a re-simulation parted from the run at and both hashes of it.</summary>
    internal const byte DifferenceChunk = 5;

    /// <summary>
    /// The chunk size the replay and the snapshot are copied at: the writer fixes it rather than taking it
    /// from the caller, so every bundle of this format carries them the same way. 256 KiB, what the CLI's
    /// autosave writes a world at and what a replay carries its own snapshot start at.
    /// </summary>
    internal const int ChunkSizeBytes = 256 * 1024;

    /// <summary>How many bytes a checkpoint chunk carries: the tick and the hash of it.</summary>
    internal const int CheckpointBytes = sizeof(long) + sizeof(ulong);

    /// <summary>
    /// How many bytes a difference chunk carries: the tick, the hash the run recorded and the hash the
    /// re-simulation reached.
    /// </summary>
    internal const int DifferenceBytes = sizeof(long) + sizeof(ulong) + sizeof(ulong);

    /// <summary>
    /// The most bytes a head takes, which bounds the names and the message a bundle may carry rather than the
    /// file. 64 KiB, as a replay's head: the failure's message is the longest of them and a run's log holds a
    /// line of at most a few kilobytes.
    /// </summary>
    internal const int HeadByteLimit = 64 * 1024;

    internal static ReadOnlySpan<byte> Magic => "EBUN"u8;
}
