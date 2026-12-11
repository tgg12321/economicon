// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The JSON Schema of one def type, for the editor a modder writes def files in: what fields a def of that
/// type has, what each of them holds and which of them it must write. Built from the registry and
/// <see cref="DefFieldType"/>, the one reading of a field the loader itself binds through, so the schema and
/// the loader cannot disagree about what a def file may hold (design section 7).
/// </summary>
/// <remarks>
/// Public, so a game's or a mod's own tooling can write the schemas of the def types it registered and not
/// only the engine's command line can (questions.md, A8 of work/m3-schema-session-checks).
/// </remarks>
public static class DefSchema
{
    // Draft-07: every keyword here means the same in it and in 2020-12, and it is the draft the editors
    // modders write JSON in document full support for (questions.md, A7).
    private const string Draft = "http://json-schema.org/draft-07/schema#";

    // The 'pack:name' rule as a validator reads it: the characters NamespacedId allows on either side of one
    // colon, each side holding at least one. Its length limit is stated beside it, as NamespacedId states it.
    // Held to NamespacedId.ReasonItIsNotAnId by a test over generated texts, since the rule is written out
    // here in a second language and could otherwise drift from the one the loader applies.
    private const string IdPattern = "^[a-z0-9_.-]+:[a-z0-9_.-]+$";

    /// <summary>
    /// The schema of the def type <paramref name="typeId"/>, as a def file writes a def of it: the
    /// <c>type</c> and <c>id</c> the loader reads off every def, and every field of the def type under the
    /// camel-case name a file writes it by.
    /// </summary>
    /// <exception cref="ArgumentException">Nothing is registered under that type ID.</exception>
    public static JsonObject Of(DefTypeRegistry registry, NamespacedId typeId)
    {
        ArgumentNullException.ThrowIfNull(registry);

        var record = registry.RecordOf(typeId) ?? throw new ArgumentException(
            $"No def type '{typeId}' is registered, so there is no schema of it to write.", nameof(typeId));

        var options = registry.Reading();
        var properties = new JsonObject
        {
            [ReservedFieldNames.Type] = new JsonObject { ["const"] = (JsonNode?)typeId.ToString() },
            [ReservedFieldNames.Id] = Id(),
        };

        // The loader reads both off every def before it knows the def type, so both are always written.
        var required = new JsonArray(
            (JsonNode?)ReservedFieldNames.Type, (JsonNode?)ReservedFieldNames.Id);

        foreach (var field in options.GetTypeInfo(record).Properties)
        {
            properties[field.Name] = Holds(typeId, field, options);
            if (field.IsRequired)
            {
                required.Add((JsonNode?)field.Name);
            }
        }

        return new JsonObject
        {
            ["$schema"] = (JsonNode?)Draft,
            ["type"] = (JsonNode?)"object",
            ["properties"] = properties,
            ["required"] = required,
        };
    }

    // What one field holds, by the kind the registry and the binder both read it as. An optional field holds
    // the same as a required one: it is absent or it is a value, never null, which the loader calls a wrong
    // value type.
    private static JsonObject Holds(
        NamespacedId typeId, JsonPropertyInfo field, JsonSerializerOptions options) =>
        DefFieldType.Of(field.PropertyType, options).Kind switch
        {
            DefFieldKind.Whole => WholeNumber(),
            DefFieldKind.Step => Step(),
            DefFieldKind.Truth => new JsonObject { ["type"] = (JsonNode?)"boolean" },

            // A rule is text whatever the rule says, and what the text may say is the rule compiler's and
            // not a schema's (goal.md, Out).
            DefFieldKind.Text or DefFieldKind.Rule => new JsonObject { ["type"] = (JsonNode?)"string" },
            DefFieldKind.Reference => Id(),
            _ => throw new NotSupportedException(
                $"The def type '{typeId}' has a field '{field.Name}' holding a list, a nested record, a " +
                $"modifier or an effect, which this schema does not state yet."),
        };

    // A count: the whole numbers a long holds, written in decimal with no point and no exponent, which is
    // what "integer" says in JSON Schema (NumberText's grammar).
    private static JsonObject WholeNumber() => new()
    {
        ["type"] = (JsonNode?)"integer",
        ["minimum"] = (JsonNode?)long.MinValue,
        ["maximum"] = (JsonNode?)long.MaxValue,
    };

    // A step: the decimal numbers a Fixed64 holds, each bound written as the text Fixed64 prints for it,
    // which reads back as exactly that bound (NumberText is the inverse of Fixed64.ToString).
    private static JsonObject Step() => new()
    {
        ["type"] = (JsonNode?)"number",
        ["minimum"] = JsonNode.Parse(Fixed64.MinValue.ToString()),
        ["maximum"] = JsonNode.Parse(Fixed64.MaxValue.ToString()),
    };

    // An ID: the def's own and every reference to another def read the same rule (DefSet, DefBinding).
    private static JsonObject Id() => new()
    {
        ["type"] = (JsonNode?)"string",
        ["maxLength"] = (JsonNode?)NamespacedId.MaxLength,
        ["pattern"] = (JsonNode?)IdPattern,
    };
}
