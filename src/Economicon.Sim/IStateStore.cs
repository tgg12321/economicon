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

    /// <summary>The 64-bit hash of exactly the bytes <see cref="WriteBytes"/> writes (design section 6).</summary>
    public ulong Hash();
}
