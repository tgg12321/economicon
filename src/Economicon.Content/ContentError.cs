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
        "unknown-def-type",
        "def-id-twice-in-pack",
        "reserved-field-name",
        "list-too-long",
        "text-too-long",
        "rule-syntax",
        "rule-type",
        "malformed-dependency-versions",
        "dependency-version-mismatch",
        "missing-reference",
        "missing-parent",
        "parent-cycle",
        "parent-chain-too-long",
        "operation-on-missing-def",
        "def-id-already-declared",
        "picture-unreadable",
        "field-out-of-range",
        "file-unreadable",
        "host-loads-no-code",
        "assembly-not-stamped-with-tier",
        "assembly-declares-no-module",
        "declared-module-unusable",
        "code-with-no-assembly-named",
        "assembly-named-without-code",
        "duplicate-module-id",
        "code-from-an-undeclared-pack",
        "module-id-outside-its-pack",
        "file-is-not-an-assembly",
        "code-needs-a-missing-member",
        "module-threw-when-made",
        "text-worded-twice-in-one-language",
        "malformed-placeholder",
        "placeholder-the-fallback-lacks",
        "unknown-widget-kind",
        "unknown-view-model",
        "screen-not-declared",
        "widget-not-on-the-screen",
        "widgets-hold-each-other",
        "widget-nested-too-deep",
        "unknown-binding",
        "binding-of-another-kind",
        "field-the-widget-kind-has-not",
        "style-class-nothing-styles",
        "text-nothing-words",
        "assembly-declares-no-screens",
        "declared-screens-unusable",
        "screens-threw-when-made",
        "screens-id-outside-its-pack",
    ];

    // Indexed by ContentStage, for the same reason: by the stage's value, which is not the order the stages
    // run in (resolving runs between binding and rules, and was numbered after the stages main already had).
    private static readonly ImmutableArray<string> StageNames =
        ["none", "reading", "ordering", "binding", "rules", "references", "resolving", "checks"];

    // The packs of a stage that reports them by ID rather than by the order they were read in.
    private static readonly Comparison<string> ByPackId = string.CompareOrdinal;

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

    /// <summary>
    /// The loading stage that found the fault. Settable with <c>with</c> because reading a file's bytes and
    /// its JSON is work a later stage also does: a def file is read on stage (b)'s behalf, so what is wrong
    /// with it is stage (b)'s finding and not stage (a)'s.
    /// </summary>
    public ContentStage Stage { get; init; }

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

    /// <summary>
    /// Whether every one of these faults is a name one pack mentioned twice, which is the one fault a stage
    /// after it still runs over: the repeat is never applied, so what is left is the set the pack would have
    /// had without it and every ID it mentioned still answers one whole, resolved def
    /// (<see cref="ContentLoad"/>, and work/engine-audio/questions.md, A4). Reads the builder, leaving it as
    /// it was.
    /// </summary>
    internal static bool NothingButANameTwice(ImmutableArray<ContentError>.Builder faults)
    {
        for (var at = 0; at < faults.Count; at++)
        {
            if (faults[at].Kind != ContentErrorKind.DefIdTwiceInPack)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The faults by pack, then by where in that pack they are, then by kind, so one pack set always reports
    /// its faults in one order whatever order they were found in - which is what makes the output of a
    /// loading stage the same on every machine. Drains the builder.
    /// </summary>
    internal static ImmutableArray<ContentError> ByPlace(ImmutableArray<ContentError>.Builder faults)
    {
        faults.Sort(static (left, right) => ComparePlace(left, right, ByPackId));
        return faults.DrainToImmutable();
    }

    /// <summary>
    /// The same faults by where they are, with the packs in the order they were read rather than by ID:
    /// <paramref name="readAt"/> gives a pack its place in the load order. A stage that finds its faults in
    /// more than one pass - the resolving stage walks what every pack did to the defs and then what every def
    /// inherits - would otherwise tell a later pack's fault before an earlier pack's, while every other stage
    /// reports pack by pack in load order and file by file. Two faults at one place keep the order the stage
    /// met them in. Drains the builder.
    /// </summary>
    internal static ImmutableArray<ContentError> InReadOrder(
        ImmutableArray<ContentError>.Builder faults, Func<string, int> readAt)
    {
        ArgumentNullException.ThrowIfNull(faults);
        ArgumentNullException.ThrowIfNull(readAt);

        var found = faults.DrainToImmutable();
        var order = new int[found.Length];
        for (var at = 0; at < order.Length; at++)
        {
            order[at] = at;
        }

        // Sorted by place and then by when it was found, so nothing depends on how the sort itself breaks a
        // tie: a run of the same pack set always reports the same order.
        Comparison<string> byLoadOrder = (left, right) => readAt(left).CompareTo(readAt(right));
        Array.Sort(order, (left, right) =>
        {
            var place = ComparePlace(found[left], found[right], byLoadOrder);
            return place != 0 ? place : left.CompareTo(right);
        });

        var sorted = ImmutableArray.CreateBuilder<ContentError>(found.Length);
        foreach (var at in order)
        {
            sorted.Add(found[at]);
        }

        return sorted.MoveToImmutable();
    }

    private static int ComparePlace(ContentError left, ContentError right, Comparison<string> packs)
    {
        var pack = packs(left.Where.Pack, right.Where.Pack);
        if (pack != 0)
        {
            return pack;
        }

        var path = string.CompareOrdinal(left.Where.Path, right.Where.Path);
        if (path != 0)
        {
            return path;
        }

        var line = left.Where.Line.CompareTo(right.Where.Line);
        if (line != 0)
        {
            return line;
        }

        var column = left.Where.Column.CompareTo(right.Where.Column);
        return column != 0 ? column : ((int)left.Kind).CompareTo((int)right.Kind);
    }

    private static void WritePlace(Utf8JsonWriter writer, ContentLocation place)
    {
        writer.WriteString("pack", place.Pack);
        writer.WriteString("path", place.Path);
        writer.WriteNumber("line", place.Line);
        writer.WriteNumber("column", place.Column);
    }
}
