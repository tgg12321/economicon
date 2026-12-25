// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The few things <c>econ report</c> reads out of a report's manifest itself, so that a listing says what
/// each report is about without printing the whole of it: the manifest's shape, which game and content the
/// run had, the file the run's log went to, and then what each kind of report alone holds - how a crashed
/// run ended, its error in short and the mod it was raised in; a moment's note and the ticks its picture and
/// its save stand at. Everything else a manifest holds is passed on word for word
/// (<see cref="ReportInFull.Manifest"/>), so this is the one place the verb knows a field of it by name.
/// </summary>
internal static class WhatTheManifestSays
{
    /// <summary>
    /// How much of an error or a note a listing holds. A line each: of an error its type and the message's
    /// first line, of a moment the first line of the note, cut at this to keep a page of twenty reports a
    /// page, with the whole of it in the report itself.
    /// </summary>
    internal const int MostOfANoteOrErrorListed = 160;

    /// <summary>The shape of the manifest, or null where it says none.</summary>
    public static int? Shape(JsonElement manifest) =>
        manifest.TryGetProperty("formatVersion", out var version)
        && version.ValueKind is JsonValueKind.Number
        && version.TryGetInt32(out var shape)
            ? shape
            : null;

    /// <summary>
    /// Whether the run did not end properly at all, which is what a later start reported from disk, as
    /// against an error the run itself caught and reported.
    /// </summary>
    public static bool? UncleanExit(JsonElement manifest) =>
        manifest.TryGetProperty("uncleanExit", out var ending)
            ? ending.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null,
            }
            : null;

    /// <summary>
    /// The error in short: its type and the first line of its message, bounded. Null for a run that did not
    /// end, which left nobody to say what the error was.
    /// </summary>
    public static string? Error(JsonElement manifest)
    {
        if (!manifest.TryGetProperty("error", out var error) || error.ValueKind is not JsonValueKind.Object)
        {
            return null;
        }

        var type = Text(error, "type");
        var message = FirstLineOf(Text(error, "message"));
        var both = (type, message) switch
        {
            (null, null) => null,
            (null, { } said) => said,
            ({ } named, null) => named,
            ({ } named, { } said) => $"{named}: {said}",
        };

        return AtMostAPreview(both);
    }

    /// <summary>
    /// The first line of the note the player typed, bounded, or null where the manifest holds none - which
    /// every crash report is, because nobody typed one.
    /// </summary>
    public static string? Note(JsonElement manifest) => AtMostAPreview(FirstLineOf(Text(manifest, "note")));

    /// <summary>
    /// The publication tick the picture in the report drew, or null where it drew none, the capture failed
    /// to select a frame, or the report holds no picture at all.
    /// </summary>
    public static long? PictureTick(JsonElement manifest) => Tick(manifest, "picture", "shownTick");

    /// <summary>
    /// The tick the world had reached when the save in the report was copied, which stands past the
    /// picture's own (docs/formats/moment-report-file.md). Null where the report holds no save.
    /// </summary>
    public static long? SaveTick(JsonElement manifest) => Tick(manifest, "save", "tick");

    /// <summary>The game that was running, as it published its own name and version.</summary>
    public static string? Game(JsonElement manifest) => Text(manifest, "game");

    /// <summary>
    /// The one number that says two runs had loaded the same content, which is what matches a report to its
    /// own save or to a replay, or null where the run had loaded none.
    /// </summary>
    public static string? ContentFingerprint(JsonElement manifest) => Text(manifest, "contentFingerprint");

    private static long? Tick(JsonElement manifest, string evidence, string name) =>
        manifest.TryGetProperty(evidence, out var found)
        && found.ValueKind is JsonValueKind.Object
        && found.TryGetProperty(name, out var tick)
        && tick.ValueKind is JsonValueKind.Number
        && tick.TryGetInt64(out var reached)
            ? reached
            : null;

    // Cut to the bound, and never in the middle of a character: a note holds whatever the player could type,
    // characters outside the basic plane among them, which are two UTF-16 units and must not be halved.
    private static string? AtMostAPreview(string? line)
    {
        if (line is not { Length: > MostOfANoteOrErrorListed })
        {
            return line;
        }

        var units = char.IsHighSurrogate(line[MostOfANoteOrErrorListed - 1])
            ? MostOfANoteOrErrorListed - 1
            : MostOfANoteOrErrorListed;
        return line[..units];
    }

    /// <summary>The mod the error was raised in, or null where no mod's code was in its stack.</summary>
    public static ReportMod? ModThatRaisedIt(JsonElement manifest) =>
        manifest.TryGetProperty("modThatRaisedIt", out var mod) && mod.ValueKind is JsonValueKind.Object
            ? new ReportMod(Text(mod, "id"), Text(mod, "version"), Text(mod, "module"))
            : null;

    /// <summary>
    /// The file in the report the run's recent log went to, or null where the report holds none - a run that
    /// kept no log, or one whose log could not be written beside the manifest.
    /// </summary>
    public static string? LogFile(JsonElement manifest) =>
        manifest.TryGetProperty("recentLog", out var log) && log.ValueKind is JsonValueKind.Object
            ? Text(log, "file")
            : null;

    private static string? Text(JsonElement written, string name) =>
        written.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String
            ? value.GetString()
            : null;

    // A message of several lines reads as one line in a listing: the lines after the first are the ones a
    // reader of the report itself wants.
    private static string? FirstLineOf(string? message)
    {
        if (message is null)
        {
            return null;
        }

        var end = message.AsSpan().IndexOfAny('\r', '\n');
        return end < 0 ? message : message[..end];
    }
}
