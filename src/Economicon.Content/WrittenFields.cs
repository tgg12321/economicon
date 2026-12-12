// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The fields one def or one nested record was written with, as the binder reads them: the members of a
/// record of one file, or the fields a merge left when one tree was written over another
/// (<see cref="MergedFields"/>), which is the shape a def with a parent or a patched def takes. Every field
/// already knows its own name, value and position, so the two cases differ only in where the fields are read
/// from and nothing is copied for either.
/// </summary>
internal readonly struct WrittenFields
{
    private readonly ContentValue _record;
    private readonly MergedFields? _merged;

    /// <summary>The fields of a record of one file, in the order that file wrote them.</summary>
    public WrittenFields(ContentValue record)
    {
        _record = record;
        Where = record.Where;
    }

    /// <summary>The fields a merge left, for a def that no one file holds whole.</summary>
    public WrittenFields(MergedFields merged)
    {
        _merged = merged;
        Where = merged.Where;
    }

    /// <summary>Where the def or nested record itself was written.</summary>
    public ContentLocation Where { get; }

    /// <summary>How many fields were written.</summary>
    public int Count => _merged?.Count ?? _record.ChildCount;

    /// <summary>One field as it stands, in the order the fields are to be read.</summary>
    public MergedField At(int index) =>
        _merged is { } merged ? merged.At(index) : new MergedField(_record.Child(index), null);
}
