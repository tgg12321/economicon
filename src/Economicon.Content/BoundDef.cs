// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// A def bound to an instance of its def type, with the pack, file and line of every value in it. The
/// positions are kept beside the record rather than in it, so a def type stays a plain immutable record and
/// a later child can still print where each value came from (design section 7).
/// </summary>
public sealed class BoundDef
{
    private readonly FieldPositions _positions;

    internal BoundDef(
        NamespacedId typeId,
        NamespacedId id,
        ContentLocation where,
        object value,
        FieldPositions fields,
        ImmutableArray<BoundReference> references)
    {
        TypeId = typeId;
        Id = id;
        Where = where;
        Value = value;
        _positions = fields;
        References = references;
    }

    /// <summary>The def type this def named, which its record type is registered under.</summary>
    public NamespacedId TypeId { get; }

    /// <summary>The def's own ID.</summary>
    public NamespacedId Id { get; }

    /// <summary>Where the def itself was written: the pack, the file and the line it opens on.</summary>
    public ContentLocation Where { get; }

    /// <summary>The def, an instance of its registered record type.</summary>
    public object Value { get; }

    /// <summary>Every bound field, in the order the fields were written.</summary>
    public ImmutableArray<BoundField> Fields => _positions.All(Where);

    /// <summary>
    /// Where the def's values were written, kept so that the database built from this def can say which pack
    /// set each of them once the load itself is gone (<see cref="DefDatabase.PackOfField"/>).
    /// </summary>
    internal FieldPositions Positions => _positions;

    /// <summary>
    /// Every reference the def wrote, with the <c>pack:name</c> it named: the record holds the target's dense
    /// ID, and this is what names that target in a fault and in a printed def.
    /// </summary>
    internal ImmutableArray<BoundReference> References { get; }

    /// <summary>
    /// Where the value of one field was written, or <see langword="null"/> when the def has no field of that
    /// path. A linear scan, which is right for the dozen or so fields of one def; something that wants every
    /// position of a whole pack reads <see cref="Fields"/> in order instead.
    /// </summary>
    public ContentLocation? WhereOf(string fieldPath) => _positions.WhereOf(Where, fieldPath);
}
