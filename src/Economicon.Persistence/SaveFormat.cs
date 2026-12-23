// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The layout of a save file, <c>save.esav</c> (design section 6, documented in
/// <c>docs/formats/save-file.md</c>): a head that says what built the world and what it needs to be loaded,
/// then chunks of the world itself to the end of the file.
/// </summary>
/// <remarks>
/// <code>
/// head, once, identity first so a refusal needs only the first bytes:
///   "ESAV"                         the four opening bytes
///   u8    format version           this layout's own version
///   u32   simulation version       the engine behaviour the world was saved on
///   i64   tick                     the tick the world was at, so a browser needs only the head
///   u32 + bytes                    the hash over the defs of the content; no bytes names no content
///   u32   pack count               then, for each pack in the order it was loaded in:
///     u32 + bytes                    its pack ID
///     i32, i32, i32                  its version: major, minor, patch
///   u32   code file count          version 2 only, then for each assembly a pack of the run brought:
///     u32 + bytes                    the ID of the pack that carried it
///     u32 + bytes                    its path inside that pack
///     u64                            the hash of the bytes it was loaded from
///   u32   module count             then, for each module in registration order:
///     u32 + bytes                    its 'pack:name' ID
///     i32, i32, i32                  its version: major, minor, patch
///   u32   store count              then, for each store in the world's own store order:
///     u32 + bytes                    its 'pack:name' ID
///     i32                            the version its module declares it at
///
/// then chunks to the end of the file, each:
///   u8    kind
///   u32 + bytes                    the chunk's bytes
///
/// a snapshot chunk carries a stretch of the world snapshot's own bytes, so the snapshot chunks joined in
/// the order they appear are the bytes a saved world reads from; a session chunk carries the state of the
/// session that was playing the world, as
///   u32   slot count               then that many i64: the next sequence number of each player slot
///   u32 + bytes                    the turn this peer was sent and has not yet run
///   u32   command count            then that many, each a command sent for a tick that has not come:
///     u32 + ASCII                  its type's string ID
///     i32                          the player slot that sent it
///     i64                          the tick it is for
///     i64                          its sequence number in that slot
///     u32 + bytes                  its payload
/// </code>
/// The snapshot already carries the ID table, so a save names it through its snapshot rather than writing a
/// second copy that could disagree with it. A session's commands for ticks to come are not such a copy: a
/// turn puts every command of a tick into the world's queue at that tick, so the queue in a snapshot of a
/// world played in a session holds none of them, while the peer that gathers holds them all. The store
/// directory and the tick in the head are the two deliberate second namings: the directory carries versions
/// the snapshot has not, and the tick is what a save browser lists, which must not cost the decompression of
/// a world. A reader refuses a save whose head and world disagree on the tick
/// (<c>Save.RefuseAHeadTheWorldDisagreesWith</c>).
/// <para>
/// The content fingerprint is the packs, the hash over their defs and the module list: the head writes the
/// first two and the fingerprint's modules are the module list below, so a save holds one list of modules
/// and never two that could disagree. A head of no fingerprint bytes and no packs names no content at all,
/// which is what a host that fingerprints nothing writes and what every save written before a build computed
/// one holds; packs with no hash, or a hash of any length but this build's eight bytes, is refused.
/// </para>
/// <para>
/// The code the packs brought is the fingerprint's fourth part, and a save that holds it is of version 2: a
/// reader of version 1 would read the count as a chunk kind, so the version is what says the part is there.
/// A save whose packs brought no code is written at version 1 and is the save version 1 wrote, byte for
/// byte, which is what keeps every save of a game with no code mods where it was. This build reads both, the
/// way a zip entry names the lowest version that can extract it rather than the newest its writer knew
/// (work/m6-code-fingerprint/progress.md, T3).
/// </para>
/// <para>
/// A chunk says how long it is before it says anything else, so a reader can step over a kind it does not
/// know: a later build may add a kind without raising the format version, and only a change that breaks a
/// reader of this version raises it.
/// </para>
/// </remarks>
internal static class SaveFormat
{
    /// <summary>
    /// The newest version of this layout, raised when a change breaks a reader of the version before, and
    /// the version a save that carries the code of its packs is written at.
    /// </summary>
    internal const int Version = 2;

    /// <summary>
    /// The version a save whose packs brought no code is written at: the layout before the code part, which
    /// such a save is in every byte. A build reads it as well as <see cref="Version"/>.
    /// </summary>
    internal const int VersionBeforeCode = 1;

    /// <summary>
    /// Which byte of the head says what tick the world is at: right after the opening bytes, the layout
    /// version and the simulation version, where a refusal reads it from.
    /// </summary>
    internal const int TickAt = 4 + sizeof(byte) + sizeof(uint);

    /// <summary>A chunk of the world snapshot's own bytes.</summary>
    internal const byte SnapshotChunk = 1;

    /// <summary>A chunk of the state of the session that was playing the world.</summary>
    internal const byte SessionChunk = 2;

    /// <summary>
    /// The chunk size a snapshot is written at: the writer fixes it rather than taking it from the caller,
    /// so every save of this format carries its world the same way and a reader needs no number of its own
    /// for it. 256 KiB, what the CLI's autosave writes a world at.
    /// </summary>
    internal const int SnapshotChunkSizeBytes = 256 * 1024;

    /// <summary>How many bytes a chunk takes before its own: its kind and its length.</summary>
    internal const int ChunkHeaderBytes = FileChunks.HeaderBytes;

    /// <summary>
    /// The most bytes a head takes, which bounds the module list and store directory a save may name rather
    /// than the file.
    /// </summary>
    internal const int HeadByteLimit = 64 * 1024;

    /// <summary>
    /// The most bytes a session chunk takes: a slot count, its sequence numbers, one turn, and the commands
    /// sent for ticks that have not come. A session built with the default capacities holds at most about
    /// 196 KiB of those commands, so this leaves a host that raises them some room before a save refuses.
    /// </summary>
    internal const int SessionByteLimit = 1024 * 1024;

    /// <summary>
    /// The fewest bytes one of a session's kept commands takes, which bounds how many a chunk of a given
    /// length can hold: a type ID of no bytes, a slot, a tick, a sequence number and an empty payload.
    /// </summary>
    internal const int SmallestCommandBytes =
        sizeof(uint) + sizeof(int) + sizeof(long) + sizeof(long) + sizeof(uint);

    internal static ReadOnlySpan<byte> Magic => "ESAV"u8;
}
