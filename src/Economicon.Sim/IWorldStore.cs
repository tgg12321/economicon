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

    /// <summary>
    /// Whether any of the store's values is a content reference, which is what a load has to put on this
    /// run's numbering before it restores the store (<see cref="World.RemapWhatWasChecked"/>). Registration
    /// data: it is the same for the store's whole life.
    /// </summary>
    public bool HoldsContentReferences { get; }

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

    /// <summary>
    /// Rewrites every content reference in <paramref name="bytes"/>, this store's checked byte form, to the
    /// dense ID <paramref name="remap"/> gives the content it names, leaving the store itself untouched: a
    /// load rewrites the bytes it is about to read, so a remap it refuses leaves the world as it was. Only a
    /// store whose <see cref="HoldsContentReferences"/> is true is asked.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// A reference names content this run has not, naming the store and the content.
    /// </exception>
    public void RemapContentReferences(Span<byte> bytes, ContentRemap remap);

    /// <summary>What the system now running declared it does with the store; none between two runs.</summary>
    public void DeclaredAs(DeclaredAccess access);

    /// <summary>
    /// Marks the store written, so its next hash hashes it again: the world does it for every store a system
    /// declared to write, once that system has run (design section 6).
    /// </summary>
    public void MarkWritten();
}
