// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Economicon.Content;

/// <summary>
/// One field of a def type a reference can be reached through: the reference itself, a list of references, a
/// nested record holding some, or a list of such records. Worked out once for a load from the metadata the
/// compiler wrote, so a def type with no reference anywhere in it is known to have none and a load of 20,000
/// defs of such a type does no work at all for references.
/// </summary>
/// <param name="Name">The field's name as a def file writes it, which is what a fault's field path is built of.</param>
/// <param name="IsList">Whether the field holds a list of them rather than one.</param>
/// <param name="Get">How to read the field off a def, or off the nested record that holds it.</param>
/// <param name="Inside">
/// The places inside the nested record this field holds, or empty when the field holds references itself.
/// </param>
internal sealed record DefReferencePlace(
    string Name, bool IsList, Func<object, object?> Get, ImmutableArray<DefReferencePlace> Inside)
{
    /// <summary>Whether the field holds references itself, rather than a record that holds some.</summary>
    public bool IsReference => Inside.IsEmpty;

    /// <summary>
    /// Every place a reference can be reached through in one record, in the order the record declares its
    /// fields. A record cannot contain itself (<see cref="DefTypeRegistry"/> refuses one that does), so the
    /// walk down the nested records always ends.
    /// </summary>
    public static ImmutableArray<DefReferencePlace> Of(JsonTypeInfo record, JsonSerializerOptions options)
    {
        var places = ImmutableArray.CreateBuilder<DefReferencePlace>();
        foreach (var property in record.Properties)
        {
            var field = DefFieldType.Of(property.PropertyType, options);
            var isList = field.Kind == DefFieldKind.List;
            var held = isList ? field.Element! : property.PropertyType;
            switch (DefFieldType.Of(held, options).Kind)
            {
                case DefFieldKind.Reference:
                    places.Add(new DefReferencePlace(property.Name, isList, property.Get!, []));
                    break;

                case DefFieldKind.Record:
                    var inside = Of(options.GetTypeInfo(held), options);
                    if (!inside.IsEmpty)
                    {
                        places.Add(new DefReferencePlace(property.Name, isList, property.Get!, inside));
                    }

                    break;

                default:
                    break;
            }
        }

        return places.DrainToImmutable();
    }
}
