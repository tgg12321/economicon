// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The files <c>econ content schema</c> writes: one JSON Schema per registered def type, and one for a whole
/// def file that points at each of them. Building a schema is the engine's
/// (<see cref="DefSchema"/>); naming a file and writing its bytes is the host's, which is what this is
/// (questions.md, A9 of work/m3-schema-session-checks).
/// </summary>
internal static class SchemaFiles
{
    /// <summary>The schema of a whole def file: a list whose items pick the schema of the type each def names.</summary>
    public const string OfADefFile = "defs.schema.json";

    private const string Suffix = ".schema.json";

    /// <summary>
    /// What a def type's ID becomes in a file name. A def type ID is lowercase letters, digits, '_', '-' and
    /// '.' on either side of one colon (<see cref="NamespacedId.ReasonItIsNotAnId"/>), so a character the ID
    /// rule forbids is one no two IDs can be told apart by: putting it where the colon was maps every ID to
    /// one name and back. It is also unreserved in a URI, so the name needs no escaping where one schema
    /// points at another.
    /// </summary>
    private const char InsteadOfTheColon = '~';

    // The same bytes on every machine and in every culture: Utf8JsonWriter indents with the host's own line
    // ending unless it is told otherwise (CRLF on Windows), and a golden copy compared byte for byte on
    // three operating systems cannot have one. The relaxed encoder leaves the ID rule's one-or-more sign as
    // itself rather than as its numeric escape, which is the same string to a validator and not to the
    // modder reading the file.
    private static readonly JsonWriterOptions Formatting = new()
    {
        Indented = true,
        IndentCharacter = ' ',
        IndentSize = 2,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Writes the schema of every def type of <paramref name="defTypes"/> into <paramref name="folder"/>,
    /// making the folder if it is not there, and returns each def type with the file it was written to, in
    /// registration order. A file of the same name is replaced; anything else in the folder is left alone,
    /// because the folder is the caller's and may hold a modder's own schemas beside these.
    /// </summary>
    /// <exception cref="IOException">The folder or one of the files could not be written.</exception>
    public static ImmutableArray<SchemaListed> Write(string folder, DefTypeRegistry defTypes)
    {
        Directory.CreateDirectory(folder);

        var typeIds = defTypes.TypeIds;
        var written = ImmutableArray.CreateBuilder<SchemaListed>(typeIds.Length);
        var ofEachDefType = new JsonArray();
        foreach (var typeId in typeIds)
        {
            var file = FileNameOf(typeId);
            Write(folder, file, DefSchema.Of(defTypes, typeId));
            written.Add(new SchemaListed(typeId.ToString(), file));
            ofEachDefType.Add((JsonNode?)new JsonObject { ["$ref"] = (JsonNode?)file });
        }

        // No def type is no def file either: a list that may hold nothing of any kind is not a schema that
        // helps anyone, and the verb says instead that no def types reached the run.
        if (written.Count > 0)
        {
            Write(folder, OfADefFile, OfEveryDefType(ofEachDefType));
        }

        return written.DrainToImmutable();
    }

    /// <summary>
    /// The file a def type's schema is written to: its ID with the colon's place taken by a character no ID
    /// may hold, under a suffix an editor matches schemas by. The suffix also keeps the name off everything
    /// a file system does to one of its own: a name ending in a dot no longer does, and the part before the
    /// first dot is never a word Windows keeps for a device, because it holds the separator.
    /// </summary>
    private static string FileNameOf(NamespacedId typeId) =>
        typeId.ToString().Replace(':', InsteadOfTheColon) + Suffix;

    private static JsonObject OfEveryDefType(JsonArray ofEachDefType) => new()
    {
        // The draft first, and the file's own name after it, which Write adds as it adds it to every schema.
        ["$schema"] = (JsonNode?)DefSchema.Draft,
        ["type"] = (JsonNode?)"array",

        // One def file holds defs of several types, each naming its own in 'type', and every def type's
        // schema states that name as a constant, so exactly one of them fits any def that is right.
        ["items"] = new JsonObject { ["oneOf"] = ofEachDefType },
    };

    private static void Write(string folder, string name, JsonObject schema)
    {
        // The one thing a schema carries that depends on where it is saved, written where a reader looks
        // for it: right after the draft it is written in.
        schema.Insert(1, "$id", (JsonNode?)name);

        using var file = File.Create(Path.Combine(folder, name));
        using (var writer = new Utf8JsonWriter(file, Formatting))
        {
            schema.WriteTo(writer);
        }

        // A text file's last line ends like every other one.
        file.Write("\n"u8);
    }
}
