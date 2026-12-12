// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Content;

/// <summary>
/// What each record type's fields are and what kind each holds, worked out once for a whole write. Every def
/// of a def type writes the same fields, so finding them again for every def is work the form does not need:
/// appending the 12 MB of canonical text the bench content comes to takes 7 ms, and the walk that produced it
/// took 60 (work/m3-fingerprint/progress.md, T4).
///
/// The dictionaries are looked up and never enumerated, so what they hold reaches no written byte
/// (.claude/rules/determinism.md), and one of these belongs to one write rather than to the type.
/// </summary>
internal sealed class CanonicalFields(JsonSerializerOptions options)
{
    private readonly Dictionary<Type, CanonicalField[]> _byRecord = [];
    private readonly Dictionary<Type, DefFieldType> _byField = [];

    /// <summary>The fields of a record in the order its type declares them.</summary>
    public CanonicalField[] Of(Type record)
    {
        if (_byRecord.TryGetValue(record, out var fields))
        {
            return fields;
        }

        fields = [.. options.GetTypeInfo(record).Properties.Select(property =>
            new CanonicalField(property.Name, property.Get!, KindOf(property.PropertyType), property.PropertyType))];
        _byRecord.Add(record, fields);
        return fields;
    }

    /// <summary>The kind a C# type is written as, which is the same for every value of it.</summary>
    public DefFieldType KindOf(Type held)
    {
        if (_byField.TryGetValue(held, out var kind))
        {
            return kind;
        }

        kind = DefFieldType.Of(held, options);
        _byField.Add(held, kind);
        return kind;
    }
}
