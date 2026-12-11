// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// What maps the dense integers a world's bytes use back to <c>pack:name</c>: every snapshot carries one
/// (design sections 4.3 and 6). A dense integer means nothing outside the run that assigned it, so a save
/// that is to be read after a pack was added or removed can only be remapped through this table. It is
/// collected by an <see cref="IdTableBuilder"/> and nothing changes it afterwards.
/// </summary>
/// <remarks>
/// Its byte form, version 1, written and read with <see cref="ByteWriter"/> and <see cref="ByteReader"/>:
/// the version, how many sections follow, then each section as its own ID, how many entries follow, and
/// each entry as its dense ID and the <c>pack:name</c> it maps to. Sections are in ascending order of their
/// ID and a section's entries in ascending order of their dense ID, so one table has one byte form and a
/// reader can refuse a repeated ID by the order alone.
/// </remarks>
public sealed class IdTable
{
    private const uint FormVersion = 1;

    // A section is at least its ID's length, the shortest ID there can be and its entry count; an entry at
    // least its dense ID and its name's length. Eight bytes is under both and is what a count is checked
    // against, so a count no input could really hold is refused before anything is made for it.
    private const int SmallestSectionBytes = 8;
    private const int SmallestEntryBytes = 8;

    private readonly IdTableSection[] _sections;

    internal IdTable(IdTableSection[] sections) => _sections = sections;

    /// <summary>The section that numbers the stores of a world, in the order the world registered them.</summary>
    public static NamespacedId StoreSection { get; } = new("engine:stores");

    /// <summary>
    /// The section that numbers the loaded defs. The engine leaves it empty; the content database fills it
    /// with the dense IDs it gives defs.
    /// </summary>
    public static NamespacedId ContentSection { get; } = new("engine:content");

    /// <summary>How many sections the table holds.</summary>
    public int SectionCount => _sections.Length;

    /// <summary>The <paramref name="index"/>th section, counting in ascending order of the sections' IDs.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no such section.</exception>
    public IdTableSection SectionAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _sections.Length);
        return _sections[index];
    }

    /// <summary>The section <paramref name="id"/> names, or false when the table has none.</summary>
    public bool TryGetSection(NamespacedId id, out IdTableSection? section)
    {
        foreach (var held in _sections)
        {
            if (held.Id == id)
            {
                section = held;
                return true;
            }
        }

        section = null;
        return false;
    }

    /// <summary>Writes the table's byte form.</summary>
    /// <exception cref="ByteFormatException">The table is longer than the writer's limit.</exception>
    public void WriteBytes(ByteWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteUInt32(FormVersion);
        writer.WriteCount(_sections.Length);
        foreach (var section in _sections)
        {
            writer.WriteNamespacedId(section.Id);
            writer.WriteCount(section.Count);
            for (var entry = 0; entry < section.Count; entry++)
            {
                writer.WriteUInt32((uint)section.DenseIdAt(entry));
                writer.WriteNamespacedId(section.NameAt(entry));
            }
        }
    }

    /// <summary>
    /// Reads a table from bytes that may come from anyone: a save, a replay, another player. Every count is
    /// held to the limits the caller passes and to the bytes really left, and every rule of the form is
    /// checked, so whatever the bytes are the result is a table or a refusal.
    /// </summary>
    /// <param name="reader">The bytes, positioned at the table's version.</param>
    /// <param name="maxSections">The most sections the caller accepts.</param>
    /// <param name="maxEntriesPerSection">The most entries the caller accepts in one section.</param>
    /// <exception cref="ArgumentOutOfRangeException">A limit is negative.</exception>
    /// <exception cref="ByteFormatException">The bytes are not a table of this form.</exception>
    public static IdTable Read(ref ByteReader reader, int maxSections, int maxEntriesPerSection)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxSections);
        ArgumentOutOfRangeException.ThrowIfNegative(maxEntriesPerSection);

        // Where the table began, so a refusal says which byte of the table went wrong whatever the table is
        // read out of.
        var start = reader.Remaining;
        var version = reader.ReadUInt32("IdTable.Version");
        if (version != FormVersion)
        {
            throw Refused(start, reader.Remaining, "IdTable.Version", FormattableString.Invariant(
                $"an ID table's version is {FormVersion}, found {version}"));
        }

        var sections = new IdTableSection[reader.ReadCount("IdTable.SectionCount", maxSections, SmallestSectionBytes)];
        var before = default(NamespacedId);
        for (var index = 0; index < sections.Length; index++)
        {
            sections[index] = ReadSection(ref reader, start, maxEntriesPerSection);

            // Ascending and never equal, which refuses a section read twice as well as one out of order.
            if (index > 0 && sections[index].Id.CompareTo(before) <= 0)
            {
                throw Refused(start, reader.Remaining, "IdTable.SectionId", FormattableString.Invariant(
                    $"an ID table's sections are in ascending order of their ID, and '{sections[index].Id}' does not come after '{before}'"));
            }

            before = sections[index].Id;
        }

        return new IdTable(sections);
    }

    private static IdTableSection ReadSection(ref ByteReader reader, int start, int maxEntries)
    {
        var id = reader.ReadNamespacedId("IdTable.SectionId");
        if (id == default)
        {
            throw Refused(start, reader.Remaining, "IdTable.SectionId", "an ID table's section is named 'pack:name', and this one has no text");
        }

        var count = reader.ReadCount("IdTable.EntryCount", maxEntries, SmallestEntryBytes);
        var denseIds = new int[count];
        var names = new NamespacedId[count];
        var seen = new HashSet<NamespacedId>(count);
        for (var entry = 0; entry < count; entry++)
        {
            var denseId = reader.ReadUInt32("IdTable.DenseId");
            if (denseId > int.MaxValue)
            {
                throw Refused(start, reader.Remaining, "IdTable.DenseId", FormattableString.Invariant(
                    $"a dense ID is at most {int.MaxValue}, found {denseId}"));
            }

            denseIds[entry] = (int)denseId;

            // Ascending and never equal, which refuses an entry read twice as well as one out of order.
            if (entry > 0 && denseIds[entry] <= denseIds[entry - 1])
            {
                throw Refused(start, reader.Remaining, "IdTable.DenseId", FormattableString.Invariant(
                    $"section '{id}' has its entries in ascending order of their dense ID, and {denseIds[entry]} does not come after {denseIds[entry - 1]}"));
            }

            names[entry] = reader.ReadNamespacedId("IdTable.Name");
            if (names[entry] == default)
            {
                throw Refused(start, reader.Remaining, "IdTable.Name", FormattableString.Invariant(
                    $"dense ID {denseIds[entry]} of section '{id}' maps to 'pack:name', and this one has no text"));
            }

            if (!seen.Add(names[entry]))
            {
                throw Refused(start, reader.Remaining, "IdTable.Name", FormattableString.Invariant(
                    $"section '{id}' maps '{names[entry]}' twice, and one name has one dense ID"));
            }
        }

        return new IdTableSection(id, denseIds, names);
    }

    // The byte the refused value ends at, counted from the table's own start: the reader gives what is left
    // of the input and not where it is in it, and a table may be read out of the middle of a snapshot.
    private static ByteFormatException Refused(int start, int left, string what, string reason) =>
        new(
            FormattableString.Invariant($"At byte {start - left} of the ID table, reading {what}: {reason}."),
            start - left,
            what);
}
