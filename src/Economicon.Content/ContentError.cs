// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;

namespace Economicon.Content;

/// <summary>
/// One thing wrong with a pack, told the way design section 7 requires: the pack, the file, the line and the
/// column, the loading stage that found it, what kind of fault it is, the IDs it is about, and a sentence for
/// the person who has to fix it. Every loading stage reports through this one type, so a game and the
/// <c>econ</c> tool show every content fault the same way.
/// </summary>
public sealed record ContentError
{
    // Indexed by ContentErrorKind, so a kind's name is a lookup rather than a switch nobody can read. The
    // names are part of the output a tool matches on: changing one changes that output.
    private static readonly ImmutableArray<string> Names =
    [
        "none",
        "empty-document",
        "two-top-level-values",
        "stray-character",
        "expected-member-name",
        "missing-colon",
        "missing-value",
        "missing-comma",
        "unclosed-object",
        "unclosed-array",
        "unclosed-string",
        "unclosed-comment",
        "invalid-escape",
        "unpaired-surrogate",
        "control-character-in-string",
        "malformed-number",
        "invalid-utf8",
        "nesting-too-deep",
        "repeated-key",
        "pack-not-found",
        "file-not-in-pack",
        "path-not-inside-pack",
        "link-in-pack",
        "paths-differ-only-in-case",
        "file-too-large",
        "manifest-missing",
        "unknown-field",
        "wrong-field-type",
        "missing-field",
        "malformed-pack-id",
        "malformed-version",
        "malformed-game-versions",
        "reserved-pack-id",
        "duplicate-pack-id",
        "archive-corrupt",
        "archive-too-large",
        "too-many-entries",
        "compresses-too-well",
        "path-twice-in-pack",
        "missing-dependency",
        "dependency-cycle",
        "game-version-mismatch",
        "player-order-breaks-dependency",
    ];

    // Indexed by ContentStage, for the same reason.
    private static readonly ImmutableArray<string> StageNames = ["none", "reading", "ordering"];

    /// <summary>Reports a fault.</summary>
    /// <param name="kind">What is wrong.</param>
    /// <param name="stage">The loading stage that found it.</param>
    /// <param name="where">The pack, file, line and column the fault is at.</param>
    /// <param name="message">One sentence for the person who has to fix the pack.</param>
    public ContentError(ContentErrorKind kind, ContentStage stage, ContentLocation where, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        Kind = kind;
        Stage = stage;
        Where = where;
        Message = message;
    }

    /// <summary>What is wrong.</summary>
    public ContentErrorKind Kind { get; }

    /// <summary>The loading stage that found the fault.</summary>
    public ContentStage Stage { get; }

    /// <summary>Where the fault is.</summary>
    public ContentLocation Where { get; }

    /// <summary>One sentence for the person who has to fix the pack.</summary>
    public string Message { get; }

    /// <summary>
    /// The second place a fault is about, when it has one: the first time a repeated key was written, or the
    /// other pack that claims an ID.
    /// </summary>
    public ContentLocation? Also { get; init; }

    /// <summary>The IDs the fault is about, in the order the message names them. Empty when it names none.</summary>
    public ImmutableArray<string> Ids { get; init; } = [];

    /// <summary>The name a fault of this kind is reported under, in output and in a tool that matches on it.</summary>
    public static string NameOf(ContentErrorKind kind) =>
        (int)kind >= 0 && (int)kind < Names.Length ? Names[(int)kind] : "unknown";

    /// <summary>The name a loading stage is reported under.</summary>
    public static string NameOf(ContentStage stage) =>
        (int)stage >= 0 && (int)stage < StageNames.Length ? StageNames[(int)stage] : "unknown";

    /// <summary>
    /// Writes the fault as the JSON object every loading stage reports through: pack, path, line, column,
    /// stage, kind and message always, with the second place and the IDs only when the fault has them.
    /// </summary>
    public void WriteJson(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.WriteStartObject();
        writer.WriteString("stage", NameOf(Stage));
        writer.WriteString("kind", NameOf(Kind));
        WritePlace(writer, Where);
        writer.WriteString("message", Message);
        if (Also is { } also)
        {
            writer.WriteStartObject("also");
            WritePlace(writer, also);
            writer.WriteEndObject();
        }

        if (!Ids.IsDefaultOrEmpty)
        {
            writer.WriteStartArray("ids");
            foreach (var id in Ids)
            {
                writer.WriteStringValue(id);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    public override string ToString() => $"{Where}: {NameOf(Kind)}: {Message}";

    private static void WritePlace(Utf8JsonWriter writer, ContentLocation place)
    {
        writer.WriteString("pack", place.Pack);
        writer.WriteString("path", place.Path);
        writer.WriteNumber("line", place.Line);
        writer.WriteNumber("column", place.Column);
    }
}
