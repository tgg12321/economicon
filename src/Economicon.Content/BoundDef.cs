// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A def bound to an instance of its def type, with the pack, file and line of every value in it. The
/// positions are kept beside the record rather than in it, so a def type stays a plain immutable record and a
/// later child can still print where each value came from (design section 7).
/// </summary>
internal sealed class BoundDef(object value, BoundField[] fields)
{
    /// <summary>The def, an instance of its registered record type.</summary>
    public object Value { get; } = value;

    /// <summary>Every bound field, in the order the fields were written.</summary>
    public IReadOnlyList<BoundField> Fields { get; } = fields;

    /// <summary>Where the value of one field was written, by field path.</summary>
    public bool TryGetPosition(string fieldPath, out ContentPosition position)
    {
        foreach (var field in fields)
        {
            if (string.Equals(field.Path, fieldPath, StringComparison.Ordinal))
            {
                position = field.Position;
                return true;
            }
        }

        position = default;
        return false;
    }
}
