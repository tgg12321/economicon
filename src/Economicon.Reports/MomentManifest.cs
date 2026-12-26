// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;
using System.Text.Json;

namespace Economicon.Reports;

/// <summary>
/// The JSON a moment report's manifest is made of: which kind of report it is, which engine wrote it and
/// what the run had loaded, the note the player typed, and what became of each piece of evidence beside it
/// with the frame and the ticks each stands at (docs/formats/moment-report-file.md).
/// </summary>
/// <remarks>
/// Written with <see cref="Utf8JsonWriter"/> and no serializer, and rendered whole into a buffer before the
/// file is made, as a crash manifest is (<see cref="CrashManifest"/>): a report that could not be finished
/// leaves no half-written manifest for a reader to read as a finished report.
/// </remarks>
internal sealed class MomentManifest : IDisposable
{
    /// <summary>
    /// The shape of the manifest. A reader checks it first and raises it when a field moves or goes, so a
    /// report written by one build is never read as if it came from another. Declared as every writer of a
    /// file the engine ships declares its own (docs/formats/moment-report-file.md).
    /// </summary>
    public const int Format = 1;

    // Enough for a manifest with a long pack list and a note of the length a note box holds. The buffer
    // grows if a report needs more, which allocates: the size is here so that the usual report never has to.
    private const int BufferBytes = 8 * 1024;

    private readonly PrivateText _private;
    private readonly ArrayBufferWriter<byte> _rendered;
    private readonly Utf8JsonWriter _json;

    /// <summary>
    /// Everything a report holds that came from outside it goes through <paramref name="privateText"/>
    /// first, while it is still a string and not yet JSON - the note most of all, because the player typed
    /// whatever was in front of him.
    /// </summary>
    internal MomentManifest(PrivateText privateText)
    {
        _private = privateText;
        _rendered = new ArrayBufferWriter<byte>(BufferBytes);
        _json = new Utf8JsonWriter(_rendered, ReportJson.Options);
    }

    /// <summary>
    /// Renders the manifest of the moment <paramref name="evidence"/> describes and answers the bytes of it.
    /// They are the buffer's own, good until the next manifest is rendered into it.
    /// </summary>
    internal ReadOnlySpan<byte> Render(MomentEvidence evidence, FilesInTheReport files)
    {
        _rendered.ResetWrittenCount();
        _json.Reset();
        _json.WriteStartObject();
        _json.WriteNumber("formatVersion", Format);
        _json.WriteString("kind", ReportFolderName.WordFor(ReportKind.Moment));
        EngineBuild.OfThisEngine().WriteTo(_json, "engine", _private);
        ReportJson.WriteFacts(_json, evidence.Run, _private);
        ReportJson.WriteMachine(_json, evidence.Machine, _private);
        _json.WriteString("note", _private.ReplacedIn(evidence.Note));
        WriteThePicture(evidence.Picture, files.Picture);
        WriteTheSave(evidence.Save, files.Save, evidence.Picture?.ShownTick);
        WriteTheRecentLog(evidence.RecentLog, files.Log);
        _json.WriteEndObject();
        _json.Flush();
        return _rendered.WrittenSpan;
    }

    public void Dispose() => _json.Dispose();

    private void WriteThePicture(PictureOfTheMoment? taken, long bytes)
    {
        if (taken is not { } picture)
        {
            _json.WriteNull("picture");
            return;
        }

        _json.WriteStartObject("picture");
        WriteTheFile(picture.NotWritten is null ? MomentReport.PictureFileName : null, bytes);
        _json.WriteString("notWritten", _private.ReplacedIn(picture.NotWritten));

        // Both even where there is no picture: which frame the request selected and what it was showing are
        // what a reader needs to tell the state drawn from the state saved, and a capture that failed still
        // selected a frame.
        _json.WriteNumber("frame", picture.Frame);
        WriteTickOrNull("shownTick", picture.ShownTick);
        WriteTheViews(picture.Views);
        _json.WriteEndObject();
    }

    // Each view the frame drew, with the publication it showed. Always an array, empty where the frame drew
    // no view at all, so a reader never has to test whether the field is there.
    private void WriteTheViews(ImmutableArray<ViewInThePicture> views)
    {
        _json.WriteStartArray("views");
        foreach (var view in views.IsDefault ? [] : views)
        {
            _json.WriteStartObject();
            _json.WriteString("id", view.Id.ToString());
            WriteTickOrNull("shownTick", view.ShownTick);
            _json.WriteEndObject();
        }

        _json.WriteEndArray();
    }

    private void WriteTheSave(SaveOfTheMoment? written, long bytes, long? shownTick)
    {
        if (written is not { } save)
        {
            _json.WriteNull("save");
            return;
        }

        _json.WriteStartObject("save");
        WriteTheFile(save.NotWritten is null ? MomentReport.SaveFileName : null, bytes);
        _json.WriteString("notWritten", _private.ReplacedIn(save.NotWritten));

        // The save's own tick, never the picture's: a state copied at a boundary after the frame was
        // selected is a later state than the one the picture shows (goal.md, "Each completed report").
        _json.WriteNumber("tick", save.Tick);

        // How far the save stands past what the picture drew, which is the whole of what a reader has to
        // know to tell the two apart. None where the picture drew no publication to measure from, and none
        // where there is no save: a report with no state beside it stands nowhere relative to its picture,
        // and a distance measured from a copy that was never written could run backwards.
        WriteTickOrNull(
            "ticksAfterThePicture",
            save.NotWritten is null && shownTick is { } drawn ? save.Tick - drawn : null);
        _json.WriteEndObject();
    }

    private void WriteTheRecentLog(RecentLogCopy? copied, long bytes)
    {
        if (copied is not { } log)
        {
            _json.WriteNull("recentLog");
            return;
        }

        _json.WriteStartObject("recentLog");
        if (log.Kept is not { } lines)
        {
            WriteTheFile(null, bytes: 0);
            _json.WriteString("notWritten", _private.ReplacedIn(log.NotWritten));
            _json.WriteEndObject();
            return;
        }

        WriteTheFile(MomentReport.LogFileName, bytes);
        _json.WriteString("notWritten", _private.ReplacedIn(log.NotWritten));
        _json.WriteNumber("firstLine", lines.FirstLine);
        _json.WriteNumber("lastLine", lines.LastLine);
        _json.WriteNumber("linesNotKept", lines.LinesNotKept);
        _json.WriteEndObject();
    }

    // A file beside the manifest is named by that name alone and never by a path, which is what lets the
    // folder be carried off whole. A piece of evidence that never came names no file.
    private void WriteTheFile(string? name, long bytes)
    {
        _json.WriteString("file", name);
        _json.WriteNumber("bytes", name is null ? 0 : bytes);
    }

    private void WriteTickOrNull(string name, long? tick)
    {
        if (tick is { } reached)
        {
            _json.WriteNumber(name, reached);
        }
        else
        {
            _json.WriteNull(name);
        }
    }
}
