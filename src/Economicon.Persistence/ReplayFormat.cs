// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The layout of a replay file, <c>replay.erpl</c> (design section 6, documented in
/// <c>docs/formats/replay-file.md</c>): a head that says what run this is and what it was built from, then
/// chunks of the run itself to the end of the file.
/// </summary>
/// <remarks>
/// <code>
/// head, once, identity first so a refusal needs only the first bytes:
///   "ERPL"                         the four opening bytes
///   u8    format version           this layout's own version
///   u32   simulation version       the engine behaviour the run was recorded on
///   u32   module count             then, for each module in registration order:
///     u32 + bytes                    its 'pack:name' ID
///     i32, i32, i32                  its version: major, minor, patch
///   u32   pack count               then, for each pack of the load, in load order:
///     u32 + bytes                    its ID
///     i32, i32, i32                  its version: major, minor, patch
///   u32   code file count          version 4 only, then for each assembly a pack of the run brought:
///     u32 + bytes                    the ID of the pack that carried it
///     u32 + bytes                    its path inside that pack
///     u64                            the hash of the bytes it was loaded from
///   u64   content hash             the hash over every def those packs resolved to
///   u64   seed                     then the world inputs the run was built from, in one fixed order
///   i32   chunk size
///   i32   maximum live entity IDs
///   i32   starting entity rows
///   i32   starting entity commands
///   i32   checkpoint interval
///   i32   command capacity
///   i32   command payload byte capacity
///   i32   command payload byte limit
///   i32   event capacity
///   i32   def count                how many defs the content the world was built over came to
///
/// then chunks to the end of the file, each:
///   u8    kind
///   u32 + bytes                    the chunk's bytes
///
/// a command-log chunk carries a stretch of the command log's own bytes; the chunks of a replay, joined in
/// the order they appear, are the bytes a run writes to its 'commands.ecmd'. A checkpoint chunk carries one
/// i64 tick and the u64 state hash of that tick. A snapshot chunk carries a stretch of the world snapshot the
/// run started from, written the way a save writes one, so the snapshot chunks joined in order are the bytes
/// a saved world reads from; they come directly after the head, before any other chunk, so a replay cannot
/// say its start is a state the middle of the run reached. A replay with no snapshot chunk starts from its
/// seed. Chunks of one kind are in the order the run produced them; command-log and checkpoint chunks
/// interleave as the log's buffer happens to fill.
/// </code>
/// The code the packs brought is the fingerprint's fourth part, and a replay that holds it is of version 4:
/// a reader of version 3 would read the count as the first bytes of the content hash, so the version is what
/// says the part is there. A replay whose packs brought no code is written at version 3 and is the replay
/// version 3 wrote, byte for byte, which is what keeps every replay of a game with no code mods where it
/// was. This build reads both, the way a save does (<see cref="SaveFormat"/>,
/// work/m6-code-fingerprint/progress.md, T3 and T4).
/// <para>
/// A chunk says how long it is before it says anything else, so a reader can step over a kind it does not
/// know: a later build may add a kind without raising the format version, and only a change that breaks a
/// reader of this version raises it.
/// </para>
/// </remarks>
internal static class ReplayFormat
{
    /// <summary>
    /// The newest version of this layout, raised when a change breaks a reader of the version before, and
    /// the version a replay that carries the code of its packs is written at.
    /// </summary>
    internal const int Version = 4;

    /// <summary>
    /// The version a replay whose packs brought no code is written at: the layout before the code part,
    /// which such a replay is in every byte. A build reads it as well as <see cref="Version"/>.
    /// </summary>
    internal const int VersionBeforeCode = 3;

    /// <summary>A chunk of the command log's own bytes.</summary>
    internal const byte CommandLogChunk = 1;

    /// <summary>A chunk of one tick and the state hash it was checked at.</summary>
    internal const byte CheckpointChunk = 2;

    /// <summary>A chunk of the bytes of the world snapshot the run started from.</summary>
    internal const byte SnapshotChunk = 3;

    /// <summary>
    /// The chunk size a snapshot start is written at: the writer fixes it rather than taking it from the
    /// caller, so every replay of this format carries its snapshot the same way and a reader needs no number
    /// of its own for it. 256 KiB, what the CLI's autosave writes a world at.
    /// </summary>
    internal const int SnapshotChunkSizeBytes = 256 * 1024;

    /// <summary>How many bytes a chunk takes before its own: its kind and its length.</summary>
    internal const int ChunkHeaderBytes = FileChunks.HeaderBytes;

    /// <summary>How many bytes a checkpoint chunk carries: the tick and the hash of it.</summary>
    internal const int CheckpointBytes = sizeof(long) + sizeof(ulong);

    /// <summary>
    /// The most bytes a head takes, which bounds the module list a replay may name rather than the file.
    /// </summary>
    internal const int HeadByteLimit = 64 * 1024;

    internal static ReadOnlySpan<byte> Magic => "ERPL"u8;
}
