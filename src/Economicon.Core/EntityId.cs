// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Core;

/// <summary>
/// The identity of one thing that comes and goes in a world - design section 4.3's plain integer ID: the
/// storage slot it was given in the low 32 bits and the number of times that slot has been handed out in the
/// high 32. The slot is what a store indexes by; the reuse counter is what keeps the ID of a thing that is
/// gone from reaching the next thing that took its place. The layout and why it was chosen are in
/// work/m1-rng-ids/progress.md (T10).
/// </summary>
public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
{
    /// <summary>The form an ID's text has, which a message about text that is not one quotes back.</summary>
    public const string Form = "slot#reuse";

    /// <summary>What separates the slot from the reuse counter in an ID's text.</summary>
    private const char ReuseMark = '#';

    private readonly ulong _bits;

    internal EntityId(int slot, uint reuse) => _bits = (uint)slot | ((ulong)reuse << 32);

    /// <summary>The storage slot the ID was given, which a slot-indexed store looks a row up by.</summary>
    public int Slot => (int)(uint)_bits;

    /// <summary>
    /// How far the slot's reuse counter had come when the ID was made. It is bumped on every allocation and
    /// every removal, so a live ID's counter is odd and a dead one's is even, and the default ID - slot 0,
    /// counter 0 - is one no allocator can ever hand out.
    /// </summary>
    public uint Reuse => (uint)(_bits >> 32);

    // What keys the random stream of the entity, and what a fingerprint folds. Not public: an ID is made by
    // an allocator, never from bits a caller chose, and what a caller may read is the slot and the counter.
    internal ulong Bits => _bits;

    // The way back from Bits, so the slot and counter packing lives in this one file. Not public for the same
    // reason Bits is not: the bits of an ID come from an allocator, never from a caller.
    internal static EntityId FromBits(ulong bits) => new((int)(uint)bits, (uint)(bits >> 32));

    /// <summary>
    /// Reads an ID from the text <see cref="ToString"/> gives, <c>slot#reuse</c>.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="text"/> is not <c>slot#reuse</c>: no mark, more than one mark, a part that is not a
    /// plain number, or a number too large for its part.
    /// </exception>
    public static EntityId Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return TryParse(text, out var entity)
            ? entity
            : throw new ArgumentException(
                $"Entity ID '{text}' must be '{Form}', two plain numbers with one '{ReuseMark}' between them.",
                nameof(text));
    }

    /// <summary>
    /// Reads an ID from the text <see cref="ToString"/> gives, <c>slot#reuse</c>, or false when
    /// <paramref name="text"/> is not that: no mark, more than one mark, a part that is not a plain number,
    /// or a number too large for its part. For a caller that asks rather than catching a throw.
    /// </summary>
    public static bool TryParse(string text, out EntityId entity)
    {
        ArgumentNullException.ThrowIfNull(text);

        entity = default;
        var mark = text.IndexOf(ReuseMark, StringComparison.Ordinal);
        if (mark < 0
            || text.IndexOf(ReuseMark, mark + 1) >= 0
            || !int.TryParse(text[..mark], NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
            || !uint.TryParse(text[(mark + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var reuse))
        {
            return false;
        }

        entity = new EntityId(slot, reuse);
        return true;
    }

    /// <summary>
    /// The ID as <c>slot#reuse</c> - the one form it has, in plain digits whatever the machine's language, so
    /// an ID in a log or a message is the same text everywhere and reads back as the same ID.
    /// </summary>
    public override string ToString() => FormattableString.Invariant($"{Slot}{ReuseMark}{Reuse}");

    // How a log line carries the ID (JsonLinesLog): the two numbers and the mark between them, written where
    // they go, so a line about an entity costs no string. The same form ToString gives.
    internal void WriteTo(LineBuffer lines)
    {
        lines.WriteNumber(Slot);
        lines.WriteRaw([(byte)ReuseMark]);
        lines.WriteNumber(Reuse);
    }

    public bool Equals(EntityId other) => _bits == other._bits;

    public override bool Equals(object? obj) => obj is EntityId other && Equals(other);

    public override int GetHashCode() => _bits.GetHashCode();

    /// <summary>
    /// Where one ID comes in the one order the engine has for them: by slot first, then by reuse counter, so
    /// live IDs sort the way a slot-indexed store iterates its rows (design section 4.4).
    /// </summary>
    public int CompareTo(EntityId other)
    {
        var bySlot = Slot.CompareTo(other.Slot);
        return bySlot != 0 ? bySlot : Reuse.CompareTo(other.Reuse);
    }

    public static bool operator ==(EntityId left, EntityId right) => left.Equals(right);

    public static bool operator !=(EntityId left, EntityId right) => !left.Equals(right);

    public static bool operator <(EntityId left, EntityId right) => left.CompareTo(right) < 0;

    public static bool operator <=(EntityId left, EntityId right) => left.CompareTo(right) <= 0;

    public static bool operator >(EntityId left, EntityId right) => left.CompareTo(right) > 0;

    public static bool operator >=(EntityId left, EntityId right) => left.CompareTo(right) >= 0;
}
