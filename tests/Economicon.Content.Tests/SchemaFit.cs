// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace Economicon.Content.Tests;

/// <summary>
/// Whether a def file entry fits a def type's schema, read the way a validator reads the keywords that
/// decide which members an entry may write: the forms it offers, the members each form states, requires and
/// refuses, how many a body may hold and the choice between naming a parent and writing every required
/// field. No validator package is used here (goal.md, Out), so this is what lets a test say a sample def is
/// accepted rather than only that the schema is shaped a certain way.
/// </summary>
/// <remarks>
/// Bounded on purpose: the keywords that decide what one value may hold (its kind, length, pattern and
/// bounds) are read by the tests about fields instead, and a keyword this does not know of throws rather
/// than being passed over, so a schema that grows one cannot be quietly half-read.
/// </remarks>
internal static class SchemaFit
{
    // The keywords that decide which members an entry writes, which this reads. 'items' is among them
    // because a record inside a list states members of its own, and a defect there would otherwise pass.
    private static readonly ImmutableArray<string> Read =
        ["properties", "required", "additionalProperties", "anyOf", "oneOf", "const", "maxProperties", "$ref",
         "items"];

    // The keywords that decide what one value holds, which the tests about fields read instead.
    private static readonly ImmutableArray<string> LeftToTheFieldTests =
        ["$schema", "$id", "definitions", "type", "maxItems", "maxLength", "pattern",
         "minimum", "maximum"];

    /// <summary>
    /// Why no form of <paramref name="schema"/> accepts <paramref name="written"/>, or null when exactly one
    /// does, which is what the list of forms asks for.
    /// </summary>
    public static string? ReasonTheSchemaRefuses(JsonObject schema, JsonObject written)
    {
        var refused = Schemas.FormsOf(schema)
            .Select(form => ReasonItDoesNotFit(schema, form!.AsObject(), written))
            .ToArray();
        var fitting = refused.Count(static why => why is null);

        return fitting switch
        {
            1 => null,
            0 => "no form accepts it: " + string.Join("; ", refused),
            _ => $"{fitting} forms accept it, where exactly one must",
        };
    }

    /// <summary>Why the written object does not fit one form, or null when it does.</summary>
    public static string? ReasonItDoesNotFit(JsonObject schema, JsonObject form, JsonObject written)
    {
        foreach (var keyword in form)
        {
            if (!Read.Contains(keyword.Key, StringComparer.Ordinal)
                && !LeftToTheFieldTests.Contains(keyword.Key, StringComparer.Ordinal))
            {
                throw new NotSupportedException(
                    $"The schema writes '{keyword.Key}', which this reading of one does not know of.");
            }
        }

        foreach (var name in Schemas.RequiredOf(form))
        {
            if (written[name] is null)
            {
                return $"it writes no '{name}'";
            }
        }

        var states = form["properties"]?.AsObject();
        foreach (var member in written)
        {
            if (states?[member.Key] is not { } held)
            {
                // A schema that states no member of this name only refuses it where it refuses the ones
                // nobody declared; a choice under anyOf names a few members and says nothing of the rest.
                if (Schemas.RefusesUnknownFields(form))
                {
                    return $"'{member.Key}' is a member it does not state";
                }

                continue;
            }

            if (ReasonTheMemberDoesNotFit(schema, held.AsObject(), member.Key, member.Value) is { } why)
            {
                return why;
            }
        }

        return form["anyOf"] is JsonArray choices
            && choices.All(choice => ReasonItDoesNotFit(schema, choice!.AsObject(), written) is not null)
            ? "it takes neither choice the form offers"
            : null;
    }

    private static string? ReasonTheMemberDoesNotFit(
        JsonObject schema, JsonObject held, string name, JsonNode? written)
    {
        var holds = Schemas.Resolved(schema, held);
        if ((string?)holds["const"] is { } only && !string.Equals((string?)written, only, StringComparison.Ordinal))
        {
            return $"'{name}' is not '{only}'";
        }

        if (written is JsonArray items)
        {
            // A list is replaced whole, so every item a file writes stands on its own against the one item
            // schema, and a record among them is judged as a written record is anywhere else.
            return items.Select((item, at) =>
                    ReasonTheMemberDoesNotFit(schema, Schemas.ItemsOf(holds), $"{name}[{at}]", item))
                .FirstOrDefault(static why => why is not null);
        }

        if (written is not JsonObject body)
        {
            return null;
        }

        if ((int?)holds["maxProperties"] is { } most && body.Count > most)
        {
            return $"'{name}' holds {body.Count} members where it may hold {most}";
        }

        return ReasonItDoesNotFit(schema, holds, body) is { } why ? $"'{name}' does not fit: {why}" : null;
    }
}
