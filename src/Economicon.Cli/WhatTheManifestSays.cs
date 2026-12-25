// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The few things <c>econ report</c> reads out of a crash report's manifest itself: its shape, how the run
/// ended, the error in short, the mod it was raised in and the file the run's log went to. Everything else a
/// manifest holds is passed on word for word (<see cref="ReportInFull.Manifest"/>), so this is the one place
/// the verb knows a field of it by name.
/// </summary>
internal static class WhatTheManifestSays
{
    /// <summary>
    /// How much of an error a listing holds. A line each: the type and the message's first line, cut at this
    /// to keep a page of twenty reports a page, with the whole of it in the report itself.
    /// </summary>
    private const int MostOfAnErrorListed = 160;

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

        return both is { Length: > MostOfAnErrorListed } long_ ? long_[..MostOfAnErrorListed] : both;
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
