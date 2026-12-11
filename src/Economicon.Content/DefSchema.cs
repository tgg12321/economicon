// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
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
    /// <summary>
    /// The JSON Schema draft every schema here is written in, which the file a tool writes beside them - the
    /// schema of a whole def file, pointing at each def type's own - states as well. Draft-07: every keyword
    /// these schemas use means the same in it and in 2020-12, and it is the draft the editors modders write
    /// JSON in document full support for (questions.md, A7 of work/m3-schema-session-checks).
    /// </summary>
    public const string Draft = "http://json-schema.org/draft-07/schema#";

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
        Fields(typeId, record, options, properties, required);

        return new JsonObject
        {
            ["$schema"] = (JsonNode?)Draft,
            ["type"] = (JsonNode?)"object",
            ["properties"] = properties,
            ["required"] = required,
            ["additionalProperties"] = (JsonNode?)false,
        };
    }

    // Every field of a record, under the camel-case name a def file writes it by and in the order the
    // registry reads them, which is the order the record declares them in.
    private static void Fields(NamespacedId typeId, Type record, JsonSerializerOptions options,
        JsonObject properties, JsonArray required)
    {
        foreach (var field in options.GetTypeInfo(record).Properties)
        {
            properties[field.Name] = Holds(typeId, field.Name, field.PropertyType, options);
            if (field.IsRequired)
            {
                required.Add((JsonNode?)field.Name);
            }
        }
    }

    // A record nested in a def: an object of its own fields under the same rules, with no type and no id of
    // its own, because the loader reads those off the def and nowhere else.
    private static JsonObject Record(NamespacedId typeId, Type record, JsonSerializerOptions options)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        Fields(typeId, record, options, properties, required);

        return new JsonObject
        {
            ["type"] = (JsonNode?)"object",
            ["properties"] = properties,
            ["required"] = required,
            ["additionalProperties"] = (JsonNode?)false,
        };
    }

    // What one field holds, by the kind the registry and the binder both read it as. An optional field holds
    // the same as a required one: it is absent or it is a value, never null, which the loader calls a wrong
    // value type.
    private static JsonObject Holds(
        NamespacedId typeId, string field, Type held, JsonSerializerOptions options)
    {
        var holds = DefFieldType.Of(held, options);
        return holds.Kind switch
        {
            DefFieldKind.Whole => WholeNumber(),
            DefFieldKind.Step => Step(),
            DefFieldKind.Truth => new JsonObject { ["type"] = (JsonNode?)"boolean" },

            // A rule is text whatever the rule says, and what the text may say is the rule compiler's and
            // not a schema's (goal.md, Out).
            DefFieldKind.Text or DefFieldKind.Rule => Text(),
            DefFieldKind.Reference => Id(),
            DefFieldKind.List => List(typeId, field, holds.Element!, options),

            // A modifier and an effect are records of a target, a kind, a value and an optional gate, which
            // the loader walks as it walks any nested record (DefBinding.WriteValue), so the schema states
            // them the same way: their rule fields are text, like every other rule a def carries.
            DefFieldKind.Record or DefFieldKind.Modifier or DefFieldKind.Effect
                => Record(typeId, held, options),

            // The registry refuses a def type with a field of any other C# type when it is registered, so
            // there is no schema of such a def type to be asked for.
            _ => throw new NotSupportedException(
                $"The def type '{typeId}' has a field '{field}' of type {held}, which no def file can write."),
        };
    }

    // A list: an array of its one item kind, no longer than the loader binds.
    private static JsonObject List(
        NamespacedId typeId, string field, Type item, JsonSerializerOptions options)
    {
        return new JsonObject
        {
            ["type"] = (JsonNode?)"array",
            ["maxItems"] = (JsonNode?)DefSet.MaxListLength,
            ["items"] = Holds(typeId, field, item, options),
        };
    }

    // Text: as long as the loader lets one text value be. The loader counts the bytes the file wrote
    // (DefSet.MaxTextBytes) while maxLength counts the string's length, and no character of UTF-8 is fewer
    // than one byte, so this refuses no text the loader accepts; text of several bytes a character passes it
    // and is then refused at load, which is the closest a length comes to a byte limit (progress.md, T3).
    private static JsonObject Text() => new()
    {
        ["type"] = (JsonNode?)"string",
        ["maxLength"] = (JsonNode?)DefSet.MaxTextBytes,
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
