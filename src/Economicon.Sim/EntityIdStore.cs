// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The state of a world's entity ID allocator as a store of that world, so two worlds that would hand out
/// different IDs next differ in the hash trail (design section 6). Every world has one, under
/// <see cref="StoreId"/>.
/// </summary>
/// <remarks>
/// Its byte form, version 1, every number little-endian: the version (4 bytes), the number of free slots
/// (4), the number of slots ever handed out (8), each slot's reuse counter in slot order (4 each; odd is
/// alive), zero bytes up to a multiple of 8, the free slots in the order the next allocations take them (4
/// each), and zero bytes up to a multiple of 8 (work/m1-entities/progress.md, T6).
/// </remarks>
internal sealed class EntityIdStore : IWorldStore
{
    /// <summary>The ID every world's entity ID store has, which no module's store may take.</summary>
    internal const string StoreId = "engine:entity-ids";

    private const uint FormVersion = 1;
    private const int FreeCountOffset = 4;
    private const int SlotCountOffset = 8;
    private const int HeaderBytes = 16;

    private readonly XxHash3 _hasher = new();

    // The free slots, copied out of the allocator's chain to be hashed in one piece. Kept from hash to
    // hash, and as long as the allocator has slots, so it grows only when the allocator does.
    private int[] _freeSlots = [];

    // From the start: a store nobody has hashed has no hash to give.
    private bool _writtenSinceItsLastHash = true;
    private ulong _lastHash;
    private SystemStoreAccess? _check;
    private DeclaredAccess _declared;

    internal EntityIdStore(EntityIdAllocator ids) => Ids = ids;

    public NamespacedId Id { get; } = new(StoreId);

    public long HashCount { get; private set; }

    /// <summary>The allocator whose state this is.</summary>
    internal EntityIdAllocator Ids { get; }

    public void WriteBytes(IBufferWriter<byte> writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _check?.Reading(Id, _declared);

        var counters = MemoryMarshal.AsBytes(Ids.ReuseCounters);
        var free = MemoryMarshal.AsBytes(FreeSlots());
        Span<byte> header = stackalloc byte[HeaderBytes];
        writer.Write(Header(header));
        writer.Write(counters);
        writer.Write(ByteForm.ZerosAfter(counters.Length));
        writer.Write(free);
        writer.Write(ByteForm.ZerosAfter(free.Length));
    }

    /// <summary>
    /// xxHash3 with seed 0 over the byte form. A store whose allocator handed out and took back no ID since
    /// its last hash is not hashed again: it gives the hash it has.
    /// </summary>
    public ulong Hash()
    {
        _check?.Reading(Id, _declared);
        if (_writtenSinceItsLastHash)
        {
            _lastHash = HashOfTheForm();
            _writtenSinceItsLastHash = false;
            HashCount++;
        }

        return _lastHash;
    }

    public void CheckedBy(SystemStoreAccess check) => _check = check;

    public void DeclaredAs(DeclaredAccess access) => _declared = access;

    public void MarkWritten() => _writtenSinceItsLastHash = true;

    private ulong HashOfTheForm()
    {
        var counters = MemoryMarshal.AsBytes(Ids.ReuseCounters);
        var free = MemoryMarshal.AsBytes(FreeSlots());
        Span<byte> header = stackalloc byte[HeaderBytes];
        _hasher.Reset();
        _hasher.Append(Header(header));
        _hasher.Append(counters);
        _hasher.Append(ByteForm.ZerosAfter(counters.Length));
        _hasher.Append(free);
        _hasher.Append(ByteForm.ZerosAfter(free.Length));
        return _hasher.GetCurrentHashAsUInt64();
    }

    private ReadOnlySpan<byte> Header(Span<byte> header)
    {
        var slots = Ids.ReuseCounters.Length;
        BinaryPrimitives.WriteUInt32LittleEndian(header, FormVersion);
        BinaryPrimitives.WriteUInt32LittleEndian(header[FreeCountOffset..], (uint)(slots - Ids.LiveCount));
        BinaryPrimitives.WriteUInt64LittleEndian(header[SlotCountOffset..], (ulong)slots);
        return header;
    }

    private ReadOnlySpan<int> FreeSlots()
    {
        var slots = Ids.ReuseCounters.Length;
        if (_freeSlots.Length < slots - Ids.LiveCount)
        {
            _freeSlots = new int[int.Max(slots, checked(_freeSlots.Length * 2))];
        }

        return _freeSlots.AsSpan(0, Ids.CopyFreeSlots(_freeSlots));
    }
}
