// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What a schema says, read the way a validator reads it, so every test about a def type's schema asks the
/// same questions of it rather than reaching into the JSON its own way.
/// </summary>
internal static class Schemas
{
    /// <summary>The schema of the field <paramref name="name"/> of the object schema.</summary>
    public static JsonObject FieldOf(JsonObject schema, string name)
        => schema["properties"]![name]!.AsObject();

    /// <summary>
    /// What kind the object schema says the field <paramref name="name"/> holds, or null when it states no
    /// such field, so a comparison against the registry reads a missing field rather than throwing.
    /// </summary>
    public static string? KindOf(JsonObject schema, string name)
        => (string?)schema["properties"]![name]?["type"];

    /// <summary>The schema one item of a list field has to fit.</summary>
    public static JsonObject ItemsOf(JsonObject list) => list["items"]!.AsObject();

    /// <summary>
    /// The fields the object schema says a def file must write, and none where it requires nothing, as a
    /// validator reads a schema with no required list.
    /// </summary>
    public static string[] RequiredOf(JsonObject schema)
        => [.. schema["required"]?.AsArray().Select(static name => ((string?)name)!) ?? []];

    /// <summary>Every field the object schema states, in the order it states them.</summary>
    public static string[] FieldNamesOf(JsonObject schema)
        => [.. schema["properties"]!.AsObject().Select(static field => field.Key)];

    /// <summary>
    /// Every field the object schema states that the loader does not read off a def itself, which is the def
    /// type's own fields.
    /// </summary>
    public static string[] OwnFieldNamesOf(JsonObject schema)
        => [.. FieldNamesOf(schema).Where(static name => !ReservedFieldNames.Includes(name))];

    /// <summary>The forms a def file entry may take, of which a validator must find exactly one it fits.</summary>
    public static JsonArray FormsOf(JsonObject schema) => schema["oneOf"]!.AsArray();

    /// <summary>
    /// The form of an entry that writes <paramref name="operation"/>, found by the operation name the form
    /// requires rather than by where it stands, so a test names the form it asks about.
    /// </summary>
    public static JsonObject FormOf(JsonObject schema, DefOperation operation)
    {
        var forms = FormsOf(schema).Select(static form => form!.AsObject());
        return operation is DefOperation.Declare
            ? forms.Single(static form =>
                !RequiredOf(form).Any(ReservedFieldNames.Operations.Contains))
            : forms.Single(form => RequiredOf(form).Contains(ReservedFieldNames.NameOf(operation)));
    }

    /// <summary>The form of an entry that declares a def whole, writing its fields as its own members.</summary>
    public static JsonObject Declaring(JsonObject schema) => FormOf(schema, DefOperation.Declare);

    /// <summary>The object schema the fields of an operation's body have to fit, through its reference.</summary>
    public static JsonObject BodyOf(JsonObject schema, DefOperation operation)
        => Resolved(schema, FieldOf(FormOf(schema, operation), ReservedFieldNames.NameOf(operation)));

    /// <summary>
    /// What a reference points at, or the object itself when it is no reference, so a test reads a form the
    /// way a validator does rather than knowing where the shared fields are kept.
    /// </summary>
    public static JsonObject Resolved(JsonObject schema, JsonObject held)
    {
        if ((string?)held["$ref"] is not { } at)
        {
            return held;
        }

        Assert.That(at, Is.EqualTo("#/definitions/fields"), "no other reference is written");
        return schema["definitions"]!["fields"]!.AsObject();
    }

    /// <summary>
    /// The one choice of the form that holds for an entry naming no parent, or null where the form offers no
    /// choice. The loader judges an entry on every required field only when it inherits nothing
    /// (DefSet.Reading, Checked), so a form that can inherit states what it requires as a choice between
    /// naming a parent and writing those fields; this is the other side of it.
    /// </summary>
    public static JsonObject? WhenItNamesNoParent(JsonObject form)
        => form["anyOf"]?.AsArray()
            .Select(static choice => choice!.AsObject())
            .Single(static choice => !RequiredOf(choice).Contains(ReservedFieldNames.Parent));

    /// <summary>
    /// Every field the form says an entry that names no parent must write: the ones it requires of any
    /// entry and the ones only that choice adds.
    /// </summary>
    public static string[] RequiredWithoutAParentOf(JsonObject form)
    {
        var choice = WhenItNamesNoParent(form);
        return choice is null ? RequiredOf(form) : [.. RequiredOf(form), .. RequiredOf(choice)];
    }

    /// <summary>Whether a field nobody declared is a fault here, as the loader calls one at every depth.</summary>
    public static bool RefusesUnknownFields(JsonObject schema)
        => (bool?)schema["additionalProperties"] == false;
}
