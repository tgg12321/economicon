// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.HotReload;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One page of a run's content reloads, as the control API answers it and as a client pages through it: the
/// tick it was read at, how many reloads the run has had in all, which of them this page starts at and which
/// the next page starts at, and then each reload with what became of it (.claude/rules/visibility.md: output
/// is bounded, and errors say where).
/// </summary>
internal static class ReloadsJson
{
    /// <summary>Writes the page as the object a control request answers with.</summary>
    /// <param name="writer">The answer being written.</param>
    /// <param name="tick">The tick the world is sitting at, as every other answer carries.</param>
    /// <param name="reloads">The page: every reload the run has had, how many were skipped, and the page.</param>
    public static void Write(Utf8JsonWriter writer, long tick, StateListing<PackReload> reloads)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(reloads);

        writer.WriteStartObject();
        writer.WriteNumber("tick"u8, tick);
        writer.WriteNumber("total"u8, reloads.Total);
        writer.WriteNumber("from"u8, reloads.Skipped);
        writer.WriteStartArray("reloads"u8);
        foreach (var reload in reloads.Listed)
        {
            WriteTheReload(writer, reload);
        }

        writer.WriteEndArray();
        var next = reloads.Skipped + reloads.Listed.Count;
        if (next < reloads.Total)
        {
            writer.WriteNumber("next"u8, next);
        }
        else
        {
            writer.WriteNull("next"u8);
        }

        writer.WriteEndObject();
    }

    private static void WriteTheReload(Utf8JsonWriter writer, PackReload reload)
    {
        writer.WriteStartObject();
        writer.WriteNumber("tick"u8, reload.Tick);
        writer.WriteNumber("number"u8, reload.Number);
        writer.WriteString("result"u8, reload.Result);
        WriteTheFingerprint(writer, reload.Fingerprint);

        // Null where the world took the new content, which is the answer that tells a client it has
        // nothing to fix; otherwise why the world kept the content it had.
        writer.WriteString("reason"u8, reload.Reason);
        writer.WriteStartArray("refusals"u8);
        foreach (var refusal in reload.Refusals)
        {
            WriteTheRefusal(writer, refusal);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("errors"u8);
        foreach (var error in reload.Errors)
        {
            error.WriteJson(writer);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    // The content the edit carried, in the sixteen hexadecimal digits every file of this engine writes a
    // fingerprint in; null where the edit never loaded far enough to have one to name.
    private static void WriteTheFingerprint(Utf8JsonWriter writer, ulong? fingerprint)
    {
        if (fingerprint is { } value)
        {
            ReportJson.Hash(writer, "fingerprint", value);
        }
        else
        {
            writer.WriteNull("fingerprint"u8);
        }
    }

    private static void WriteTheRefusal(Utf8JsonWriter writer, ReloadRefusal refusal)
    {
        writer.WriteStartObject();
        writer.WriteString("reason"u8, refusal.Reason.ToString());
        writer.WriteStartArray("ids"u8);
        foreach (var id in refusal.Ids)
        {
            writer.WriteStringValue(id);
        }

        writer.WriteEndArray();
        writer.WriteString("message"u8, refusal.Message);
        writer.WriteEndObject();
    }
}
