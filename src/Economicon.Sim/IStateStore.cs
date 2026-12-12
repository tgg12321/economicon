// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One piece of a world's state, known by its ID: a table of dense columns, or entity storage (design
/// section 4.3). Everything that snapshots, hashes or lists world state reaches every store through this.
/// </summary>
public interface IStateStore
{
    /// <summary>The store's identity, <c>pack:name</c>, the same in every run.</summary>
    public NamespacedId Id { get; }

    /// <summary>
    /// Writes the store's fixed byte form to <paramref name="writer"/>: the same bytes on every machine for
    /// the same layout and values, whatever the writes that led to them. A snapshot stores these bytes.
    /// </summary>
    public void WriteBytes(IBufferWriter<byte> writer);

    /// <summary>
    /// The 64-bit hash of exactly the bytes <see cref="WriteBytes"/> writes (design section 6). A store that
    /// was not written since its last hash is not hashed again: it gives the hash it has.
    /// </summary>
    public ulong Hash();

    /// <summary>
    /// Whether something wrote the store since its last hash, so its next hash hashes it again rather than
    /// giving the hash it has (design section 6). It is state of the world in its own right: a snapshot
    /// keeps every store's mark, so a loaded world hashes exactly what the saved world would have.
    /// </summary>
    public bool WrittenSinceItsLastHash { get; }

    /// <summary>
    /// How many times the store was really hashed. It stays still while <see cref="Hash"/> is answered with
    /// the hash the store already has, which is how a test or a report sees that unchanged state costs nothing.
    /// </summary>
    public long HashCount { get; }
}
