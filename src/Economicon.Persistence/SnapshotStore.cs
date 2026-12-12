// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// One store as a snapshot holds it: which store it is, its byte form as the saved world wrote it, and
/// whether something had written it since its last hash. The bytes are the snapshot's own, good until the
/// snapshot is taken again.
/// </summary>
public readonly ref struct SnapshotStore
{
    internal SnapshotStore(NamespacedId id, ReadOnlySpan<byte> bytes, bool writtenSinceItsLastHash)
    {
        Id = id;
        Bytes = bytes;
        WrittenSinceItsLastHash = writtenSinceItsLastHash;
    }

    /// <summary>The store's identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>
    /// Exactly the bytes the saved world's store wrote (<see cref="Economicon.Sim.IStateStore.WriteBytes"/>),
    /// which are the bytes M1 hashes: nothing compresses or rewrites them.
    /// </summary>
    public ReadOnlySpan<byte> Bytes { get; }

    /// <summary>
    /// The store's written-since-its-last-hash mark when the snapshot was taken, so a loaded world hashes
    /// what the saved world would have hashed and gives the hash it has for the rest.
    /// </summary>
    public bool WrittenSinceItsLastHash { get; }
}
