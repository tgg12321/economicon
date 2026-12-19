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
    /// Reads <paramref name="bytes"/>, exactly what <see cref="WriteBytes"/> wrote, back into the
    /// allocator, replacing the state it held: from here on the world hands out the IDs the saved world
    /// would have handed out next.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// <paramref name="bytes"/> are not this store's byte form, or not a state an allocator of this world
    /// could be in, naming the store and what differs.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access and a system is running: a store is restored between two ticks.
    /// </exception>
    public void ReadBytes(ReadOnlySpan<byte> bytes)
    {
        CheckItCanBeRestoredFrom(bytes, out var counters, out var freeSlots);
        Ids.Restore(counters, freeSlots);
        _writtenSinceItsLastHash = true;
    }

    /// <inheritdoc/>
    public void CheckItCanBeRestoredFrom(ReadOnlySpan<byte> bytes) =>
        CheckItCanBeRestoredFrom(bytes, out _, out _);

    /// <summary>
    /// The reuse counter of each slot in <paramref name="bytes"/>, which must be a byte form this store has
    /// already checked. The world reads them to check the rows its archetypes would be restored to against
    /// the slots the saved allocator holds alive (work/m2-saves/progress.md, T6).
    /// </summary>
    internal static ReadOnlySpan<uint> ReuseCountersIn(ReadOnlySpan<byte> bytes)
    {
        var slots = (int)BinaryPrimitives.ReadUInt64LittleEndian(bytes[SlotCountOffset..]);
        return MemoryMarshal.Cast<byte, uint>(bytes.Slice(HeaderBytes, slots * sizeof(uint)));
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

    public bool WrittenSinceItsLastHash => _writtenSinceItsLastHash;

    /// <summary>Entity IDs are whole numbers, so the world's own store never makes it single-machine.</summary>
    public bool HoldsDecimalNumbers => false;

    /// <summary>The world's own store holds entity IDs and counters alone, never a content reference.</summary>
    public bool HoldsContentReferences => false;

    /// <summary>Never called: the store holds no content reference to put on this run's numbering.</summary>
    public void RemapContentReferences(Span<byte> bytes, ContentRemap remap)
    {
    }

    public void CheckedBy(SystemStoreAccess check) => _check = check;

    public void DeclaredAs(DeclaredAccess access) => _declared = access;

    public void MarkWritten() => _writtenSinceItsLastHash = true;

    // Everything a read refuses, before a counter or a free slot of the allocator has moved: the form's own
    // numbers, and that what they say is a state an allocator of this world could be in. It gives back the
    // two blocks the allocator takes its state from.
    private void CheckItCanBeRestoredFrom(
        ReadOnlySpan<byte> bytes, out ReadOnlySpan<uint> counters, out ReadOnlySpan<int> freeSlots)
    {
        _check?.Restoring(Id);

        var reader = new ByteReader(bytes);
        var length = bytes.Length;
        var (counterBytes, freeBytes) = ReadTheHeader(ref reader, length);
        counters = MemoryMarshal.Cast<byte, uint>(reader.ReadRawBytes("EntityIdStore.ReuseCounters", counterBytes));
        ByteForm.ReadTheZerosAfter(Id, ref reader, length, counterBytes, "EntityIdStore.CounterPadding");
        freeSlots = MemoryMarshal.Cast<byte, int>(reader.ReadRawBytes("EntityIdStore.FreeSlots", freeBytes));
        ByteForm.ReadTheZerosAfter(Id, ref reader, length, freeBytes, "EntityIdStore.FreeSlotPadding");

        var reason = Ids.ReasonItIsNotAState(counters, freeSlots);
        if (reason is not null)
        {
            throw Refused(length, reader.Remaining, "EntityIdStore.FreeSlots", reason);
        }
    }

    // The version and the two counts, each checked before any memory is sized by it: the slots against what
    // the world may hold alive, the free slots against the slots, and the whole form's one length against
    // the input, so the reads that follow cannot run short and bytes left over are the same refusal as
    // bytes cut short. It gives back the bytes the two blocks take.
    private (int CounterBytes, int FreeBytes) ReadTheHeader(ref ByteReader reader, int length)
    {
        var version = reader.ReadUInt32("EntityIdStore.Version");
        if (version != FormVersion)
        {
            throw Refused(length, reader.Remaining, "EntityIdStore.Version", FormattableString.Invariant(
                $"an entity ID store's byte form is version {FormVersion}, and these bytes are version {version}"));
        }

        var free = reader.ReadUInt32("EntityIdStore.FreeCount");
        var slots = reader.ReadUInt64("EntityIdStore.SlotCount");
        if (slots > (ulong)Ids.MaximumLiveIds)
        {
            throw Refused(length, reader.Remaining, "EntityIdStore.SlotCount", FormattableString.Invariant(
                $"this world holds at most {Ids.MaximumLiveIds} live IDs at once, so it handed out at most that many slots, and these bytes are of {slots}"));
        }

        if (free > slots)
        {
            throw Refused(length, reader.Remaining, "EntityIdStore.FreeCount", FormattableString.Invariant(
                $"these bytes say {free} of their {slots} slots are free"));
        }

        var counterBytes = (int)slots * sizeof(uint);
        var freeBytes = (int)free * sizeof(int);
        var wanted = HeaderBytes + Padded(counterBytes) + Padded(freeBytes);
        if (length != wanted)
        {
            throw Refused(length, length, "EntityIdStore", FormattableString.Invariant(
                $"store '{Id}' writes {wanted} bytes for {slots} slots of which {free} are free, and these bytes are {length}"));
        }

        return (counterBytes, freeBytes);
    }

    // A block of the form with the zero bytes that fill it up to a multiple of eight.
    private static int Padded(int blockBytes) => blockBytes + ByteForm.ZerosAfter(blockBytes).Length;

    // The byte the refused value ends at, counted from the store's own start.
    private ByteFormatException Refused(int length, int left, string what, string reason) =>
        ByteForm.Refused(Id, length - left, what, reason);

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
