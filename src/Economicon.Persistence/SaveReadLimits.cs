// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// What a save a caller reads may not exceed. A save comes off a disk, out of a cloud sync or from another
/// player, which is untrusted input (design section 8), so nothing is held by what its bytes claim: every
/// count is judged against these numbers and against the bytes really there. A new set is what a game gets;
/// a host reading a save from somewhere it trusts even less hands a tighter set to
/// <see cref="SaveReader.ReadMetadata"/> or <see cref="SaveReader.Load"/>.
/// </summary>
/// <remarks>
/// Only what a save could make a reader hold needs a number here. The module list, the store directory and
/// the session are bounded by the bytes that carry them, which <see cref="MaxSaveBytes"/> already bounds,
/// and have counts of their own only because a count is read before the bytes it claims. The world is the
/// one part that can come to more than the bytes that carry it, because it is compressed, so it has
/// <see cref="MaxSnapshotBytes"/>. The numbers, and the save size they allow, are in
/// work/m2-saves/progress.md (T6).
/// </remarks>
public sealed record SaveReadLimits
{
    /// <summary>
    /// The most bytes a save file may hold, counted as they arrive rather than from what the stream says its
    /// length is. 512 MiB: a save carries a whole world where a replay carries a world start and its
    /// commands, so it is the one file of this engine that grows with the world rather than with the run,
    /// and the largest world the engine has snapshotted comes to 36 MB compressed. Ten times that leaves
    /// room for the worlds a game grows to and is still far under the memory of the smallest PC the engine
    /// targets.
    /// </summary>
    public int MaxSaveBytes { get; init; } = 512 * 1024 * 1024;

    /// <summary>
    /// The most modules a save's head may name. A head is written within the 64 KiB a save allows it, which
    /// holds 455 modules named at the longest an ID may be, so no save this engine writes passes 256; a
    /// heavily modded game loads a few hundred.
    /// </summary>
    public int MaxModules { get; init; } = 256;

    /// <summary>
    /// The most stores a save's head may name. A module registers a handful of stores, so a world of
    /// <see cref="MaxModules"/> modules holds some thousands: 4,096 is past every world the engine has built
    /// and within the head's own 64 KiB, which holds 1,680 stores named at the longest an ID may be.
    /// </summary>
    public int MaxStores { get; init; } = 4096;

    /// <summary>
    /// The most bytes one chunk may carry, and the most uncompressed bytes one chunk of the world may hold.
    /// The writer fixes the chunk size at 256 KiB (<see cref="SaveFormat.SnapshotChunkSizeBytes"/>), and
    /// <see cref="ByteLimits.DefaultBlockBytes"/> leaves two orders of magnitude over it, so a save written
    /// at a larger size by a later build is still read.
    /// </summary>
    public int MaxChunkBytes { get; init; } = ByteLimits.DefaultBlockBytes;

    /// <summary>
    /// The most bytes the content fingerprint may come to. It is the one block of a head whose length the
    /// bytes themselves choose, and a fingerprint is one hash over the packs the world was built from: 256
    /// bytes is room for a hash of any size a later build picks, several times over, and within the 64 KiB
    /// the head itself is written in.
    /// </summary>
    public int MaxFingerprintBytes { get; init; } = 256;

    /// <summary>
    /// The most packs a save's head may name. A replay's head carries the same limit,
    /// <see cref="ReplayReadLimits.MaxPacks"/>, so one number says how many packs a run may have had
    /// wherever a file records which it had.
    /// </summary>
    public int MaxPacks { get; init; } = 256;

    /// <summary>
    /// The most assembly files a save's head may name as the code its packs brought. A pack carries a mod
    /// and the private libraries it needs, so a handful apiece: 1,024 is four files for every pack
    /// <see cref="MaxPacks"/> allows, and the head's own 64 KiB bounds them in bytes besides.
    /// </summary>
    public int MaxCodeFiles { get; init; } = 1024;

    /// <summary>
    /// The most player slots the session a save carries may have named. A lockstep session orders a handful
    /// of peers, so 256 is far past any game this engine plays and within the 64 KiB a session is written
    /// in, which holds 8,191 slots at the eight bytes a slot's sequence number takes.
    /// </summary>
    public int MaxPlayerSlots { get; init; } = 256;

    /// <summary>
    /// The most bytes the turn a save carries may come to. The turn travels in the session, which the writer
    /// writes within 64 KiB, so a turn can never come to more than that whatever the file says it does.
    /// </summary>
    public int MaxTurnBytes { get; init; } = 64 * 1024;

    /// <summary>
    /// The most bytes the world may come to once uncompressed. It needs a number of its own because it is
    /// the one part of a save that can be larger than the bytes that carry it: a save within
    /// <see cref="MaxSaveBytes"/> could claim a world of many gigabytes. 150 MB, what the CLI reads an
    /// autosave under, which is four times the largest world this engine has snapshotted.
    /// </summary>
    public int MaxSnapshotBytes { get; init; } = 150_000_000;
}
