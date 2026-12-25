// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;
using System.Text.Json;

namespace Economicon.Reports;

/// <summary>
/// The JSON a crash report's manifest is made of: which engine wrote it and what the run had loaded, the kind
/// of thread the error was raised on, the tick the simulation had reached, what became of each piece of
/// evidence beside it, and the error with the errors inside it.
/// </summary>
/// <remarks>
/// <para>
/// One of these is made when the guard is installed, while the process is still well, and it holds everything
/// the rendering will need: the engine's own version text and the buffer the manifest is written into. After
/// the error nothing is gathered but the tick, and failing to get even that costs a line of the manifest
/// rather than the whole of it.
/// </para>
/// <para>
/// Written with <see cref="Utf8JsonWriter"/> and no serializer: the manifest is made in a process that is
/// already failing, so nothing here reflects over a type or runs a generated writer. The whole manifest is
/// rendered into the buffer before the file is made, so a report that could not be finished leaves no
/// half-written file for a reader to trip over.
/// </para>
/// </remarks>
internal sealed class CrashManifest : IDisposable
{
    /// <summary>
    /// The shape of the manifest. A reader checks it first and raises it when a field moves or goes, so a
    /// report written by one build is never read as if it came from another. Declared as every writer of a
    /// file the engine ships declares its own, so that <c>econ help</c> advertises this format too
    /// (docs/formats/crash-report-file.md).
    /// </summary>
    public const int Format = 1;

    /// <summary>
    /// How many errors deep a chain is written. Errors that refer to each other would otherwise be written
    /// until the disk was full, and a report an agent or the owner reads has to stay readable; what is left
    /// out is counted, never dropped silently.
    /// </summary>
    internal const int InnerErrorDepth = 8;

    // Enough for a manifest with a deep chain of errors and a long pack list. The buffer grows if a report
    // needs more, which allocates: the size is here so that the usual report never has to.
    private const int BufferBytes = 64 * 1024;

    private readonly Func<long> _tickReached;
    private readonly PrivateText _private;
    private readonly EngineBuild _engine;
    private readonly ArrayBufferWriter<byte> _rendered;
    private readonly Utf8JsonWriter _json;

    /// <summary>
    /// Takes the one thing the manifest asks the run for as it is written: <paramref name="tickReached"/>,
    /// the tick the simulation had reached. Everything the manifest writes that came from outside the report
    /// goes through <paramref name="privateText"/> first, while it is still a string and not yet JSON.
    /// </summary>
    internal CrashManifest(Func<long> tickReached, PrivateText privateText)
    {
        _tickReached = tickReached;
        _private = privateText;
        _engine = EngineBuild.OfThisEngine();
        _rendered = new ArrayBufferWriter<byte>(BufferBytes);
        _json = new Utf8JsonWriter(_rendered, ReportJson.Options);
    }

    /// <summary>
    /// Renders the manifest of a run that crashed on <paramref name="thread"/> and answers the bytes of it.
    /// They are the buffer's own, good until the next manifest is rendered into it.
    /// </summary>
    internal ReadOnlySpan<byte> Render(
        CrashedRun run,
        string thread,
        Exception error,
        RecentLogCopy? log,
        CommandLogCopy? commands,
        ImmutableArray<LinesAModWrote> modLines)
    {
        Start(_engine, run, uncleanExit: false);
        _json.WriteString("thread", _private.ReplacedIn(thread));
        WriteTick(_json);
        WriteRecentLog(_json, log);
        WriteCommandLog(_json, commands);
        _json.WritePropertyName("error");
        WriteError(_json, error, InnerErrorDepth);
        WriteTheModsBehindIt(_json, error, run.Mods);
        WriteTheModsOwnLines(_json, modLines);
        return Finished();
    }

    /// <summary>
    /// Renders the manifest of a run that did not end properly - killed, cut off with the power, or faulted
    /// where no code could catch it - from the marker it left behind. There is no error object and no thread:
    /// nothing in that process ever caught anything, and the tick it had reached died with it.
    /// </summary>
    internal ReadOnlySpan<byte> RenderForARunThatDidNotEnd(RunMarker marker, LogTailCopy? log)
    {
        Start(
            marker.Engine,
            new CrashedRun(marker.Facts) { Machine = marker.Machine, LastGoodSave = marker.LastGoodSave },
            uncleanExit: true);
        _json.WriteNull("thread");
        _json.WriteNull("tick");
        WriteTheEndOfTheRunsOwnLog(_json, log);
        _json.WriteNull("commandLog");
        _json.WriteNull("error");

        // No error to read a stack off and no mod left to ask for its lines: the process that was running
        // this run's mods is long gone, and the mods it had loaded are in the list the marker carries.
        _json.WriteNull("modThatRaisedIt");
        _json.WriteStartArray("modsInTheStack");
        _json.WriteEndArray();
        _json.WriteStartArray("modLines");
        _json.WriteEndArray();
        return Finished();
    }

    public void Dispose() => _json.Dispose();

    // What every manifest opens with: which shape it is, which kind of ending it describes, which engine was
    // running, what that run had loaded, the machine and the way back. The buffer outlives one report - a
    // guard holds one of these - so whatever a report left in it is not part of the next one.
    private void Start(EngineBuild engine, CrashedRun run, bool uncleanExit)
    {
        _rendered.ResetWrittenCount();
        _json.Reset();
        _json.WriteStartObject();
        _json.WriteNumber("formatVersion", Format);
        _json.WriteBoolean("uncleanExit", uncleanExit);
        engine.WriteTo(_json, "engine", _private);
        ReportJson.WriteFacts(_json, run.Facts, _private);
        ReportJson.WriteMachine(_json, run.Machine, _private);
        _json.WriteString("lastGoodSave", _private.ReplacedIn(run.LastGoodSave));
    }

    private ReadOnlySpan<byte> Finished()
    {
        _json.WriteEndObject();
        _json.Flush();
        return _rendered.WrittenSpan;
    }

    private void WriteError(Utf8JsonWriter json, Exception error, int depth)
    {
        json.WriteStartObject();
        json.WriteString("type", error.GetType().FullName);
        json.WriteString("message", _private.ReplacedIn(error.Message));

        // A stack trace holds the file and line of every frame whose build left them behind, and those are
        // the paths of the machine the engine was built on.
        json.WriteString("stack", _private.ReplacedIn(error.StackTrace));

        var inner = InnerErrors.Of(error);
        if (depth == 0)
        {
            if (inner.Count > 0)
            {
                json.WriteNumber("innerErrorsNotWritten", inner.Count);
            }
        }
        else if (inner.Count > 0)
        {
            json.WriteStartArray("inner");
            foreach (var inside in inner)
            {
                WriteError(json, inside, depth - 1);
            }

            json.WriteEndArray();
        }

        json.WriteEndObject();
    }

    /// <summary>
    /// The mod the error was raised in and every mod its stack passed through, which is what tells a reader
    /// - and the modder - whether a crash was a mod's doing (goal.md, "Mods are named"). A run with no mods
    /// and an error no mod's code is in both leave none.
    /// </summary>
    private void WriteTheModsBehindIt(
        Utf8JsonWriter json, Exception error, ImmutableArray<ModInTheRun> mods)
    {
        var behind = TheModsBehind(error, mods);
        if (behind.IsEmpty)
        {
            json.WriteNull("modThatRaisedIt");
        }
        else
        {
            json.WritePropertyName("modThatRaisedIt");
            WriteTheMod(json, behind[0]);
        }

        json.WriteStartArray("modsInTheStack");
        foreach (var mod in behind)
        {
            WriteTheMod(json, mod);
        }

        json.WriteEndArray();
    }

    private static ImmutableArray<ModInTheRun> TheModsBehind(
        Exception error, ImmutableArray<ModInTheRun> mods)
    {
        try
        {
            return ModsInTheStack.Behind(error, mods);
        }
        catch (Exception)
        {
            // Reading a stack asks the runtime for the method of every frame, which a process that is out of
            // memory can refuse: naming the mod is worth these two lines of the manifest and never the
            // report, as asking the run for its tick is (see WriteTick).
            return [];
        }
    }

    private void WriteTheMod(Utf8JsonWriter json, ModInTheRun mod)
    {
        json.WriteStartObject();
        json.WriteString("id", _private.ReplacedIn(mod.Pack.Id));
        json.WriteString("version", _private.ReplacedIn(mod.Pack.Version));
        json.WriteString("module", _private.ReplacedIn(mod.Module));
        json.WriteEndObject();
    }

    /// <summary>
    /// What each mod wrote when it was asked for lines of its own: what it said within the bounds a report
    /// holds it to, how much was cut, and why there is no more. A mod that said nothing is not here.
    /// </summary>
    private void WriteTheModsOwnLines(Utf8JsonWriter json, ImmutableArray<LinesAModWrote> written)
    {
        json.WriteStartArray("modLines");
        foreach (var lines in written)
        {
            json.WriteStartObject();
            json.WriteString("id", _private.ReplacedIn(lines.Mod.Pack.Id));
            json.WriteString("version", _private.ReplacedIn(lines.Mod.Pack.Version));
            json.WriteString("module", _private.ReplacedIn(lines.Mod.Module));
            json.WriteString("lines", _private.ReplacedIn(lines.Lines));
            json.WriteNumber("cut", lines.Cut);
            json.WriteString("notWritten", _private.ReplacedIn(lines.NotWritten));
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private void WriteCommandLog(Utf8JsonWriter json, CommandLogCopy? copy)
    {
        if (copy is not { } commands)
        {
            json.WriteNull("commandLog");
            return;
        }

        json.WriteStartObject("commandLog");
        if (commands.NotCopied is { } reason)
        {
            json.WriteNull("file");
            json.WriteString("notCopied", _private.ReplacedIn(reason));
        }
        else
        {
            json.WriteString("file", CrashReport.CommandLogFileName);
            json.WriteNumber("bytes", commands.Bytes);
        }

        json.WriteEndObject();
    }

    private void WriteRecentLog(Utf8JsonWriter json, RecentLogCopy? copy)
    {
        if (copy is not { } log)
        {
            json.WriteNull("recentLog");
            return;
        }

        json.WriteStartObject("recentLog");
        if (log.Kept is not { } lines)
        {
            json.WriteNull("file");
            json.WriteString("notWritten", _private.ReplacedIn(log.NotWritten));
            json.WriteEndObject();
            return;
        }

        json.WriteString("file", CrashReport.LogFileName);
        json.WriteNumber("firstLine", lines.FirstLine);
        json.WriteNumber("lastLine", lines.LastLine);
        json.WriteNumber("linesNotKept", lines.LinesNotKept);
        json.WriteEndObject();
    }

    // The end of the run's own log file, copied into the report of a run that did not end. A process that
    // was killed left nothing in memory, so its log file is all the log there can be; the manifest says how
    // much of it reached the report, or why none did.
    private void WriteTheEndOfTheRunsOwnLog(Utf8JsonWriter json, LogTailCopy? copy)
    {
        if (copy is not { } log)
        {
            json.WriteNull("recentLog");
            return;
        }

        json.WriteStartObject("recentLog");
        if (log.NotWritten is { } reason)
        {
            json.WriteNull("file");
            json.WriteString("notWritten", _private.ReplacedIn(reason));
        }
        else
        {
            json.WriteString("file", CrashReport.LogFileName);
            json.WriteNumber("bytes", log.Bytes);
        }

        json.WriteEndObject();
    }

    private void WriteTick(Utf8JsonWriter json)
    {
        try
        {
            json.WriteNumber("tick", _tickReached());
        }
        catch (Exception)
        {
            // The tick is the only thing a report asks the dying run for, and a run that can no longer answer
            // - out of memory, or past a lock it will never give back - must cost this line and not the
            // report.
            json.WriteNull("tick");
        }
    }
}
