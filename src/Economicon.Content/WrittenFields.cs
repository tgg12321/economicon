// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The fields one def or one nested record was written with: the members of a record of a file, or members
/// gathered from more than one file, which is the shape a merged tree takes once inheritance and patching
/// land (goal.md of work/m3-defs-binding, "Binding keeps positions"). Every member already knows its own
/// name, value and position, so the two cases differ only in where the members are read from and nothing is
/// copied for either.
/// </summary>
internal readonly struct WrittenFields
{
    private readonly ContentValue _record;
    private readonly ImmutableArray<ContentValue> _members;

    /// <summary>The fields of a record of one file, in the order that file wrote them.</summary>
    public WrittenFields(ContentValue record)
    {
        _record = record;
        Where = record.Where;
    }

    /// <summary>
    /// Fields gathered from more than one file, for a def that no one file holds whole.
    /// </summary>
    /// <param name="where">Where the def itself is, which a field it lacks is reported at.</param>
    /// <param name="members">
    /// One member value per field, each from whichever file wrote it, in the order they are to be read.
    /// </param>
    public WrittenFields(ContentLocation where, ImmutableArray<ContentValue> members)
    {
        _members = members;
        Where = where;
    }

    /// <summary>Where the def or nested record itself was written.</summary>
    public ContentLocation Where { get; }

    /// <summary>How many fields were written, a name written twice counting twice.</summary>
    public int Count => _members.IsDefault ? _record.ChildCount : _members.Length;

    /// <summary>
    /// One field as it was written: a <see cref="ContentValueKind.Member"/> whose text is the field's name
    /// and whose one child is its value.
    /// </summary>
    public ContentValue At(int index) => _members.IsDefault ? _record.Child(index) : _members[index];
}
