// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A store as the world that owns it reaches it, whatever kind it is (a table, an entity component, the
/// entity IDs): the world tells it what the system now running declared, and marks it written.
/// </summary>
internal interface IWorldStore : IStateStore
{
    /// <summary>
    /// Whether any of the store's values is a decimal number, which makes the world that holds it a
    /// single-machine one (<see cref="World.StoresOfDecimalNumbers"/>). Registration data: it is the same
    /// for the store's whole life.
    /// </summary>
    public bool HoldsDecimalNumbers { get; }

    /// <summary>From here on the store asks <paramref name="check"/> before it is read or written.</summary>
    public void CheckedBy(SystemStoreAccess check);

    /// <summary>
    /// Refuses <paramref name="bytes"/> if they are not this store's byte form, changing nothing: what lets
    /// a world check every store of a saved state before it restores any of them, so a restore it refuses
    /// leaves the world as it was (<see cref="World.Restore(ISavedWorldState)"/>).
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// <paramref name="bytes"/> are not this store's byte form, naming the store and what differs.
    /// </exception>
    public void CheckItCanBeRestoredFrom(ReadOnlySpan<byte> bytes);

    /// <summary>
    /// Reads <paramref name="bytes"/>, exactly what <see cref="IStateStore.WriteBytes"/> wrote, back into
    /// the store, replacing what it held.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// <paramref name="bytes"/> are not this store's byte form, naming the store and what differs.
    /// </exception>
    public void ReadBytes(ReadOnlySpan<byte> bytes);

    /// <summary>What the system now running declared it does with the store; none between two runs.</summary>
    public void DeclaredAs(DeclaredAccess access);

    /// <summary>
    /// Marks the store written, so its next hash hashes it again: the world does it for every store a system
    /// declared to write, once that system has run (design section 6).
    /// </summary>
    public void MarkWritten();
}
