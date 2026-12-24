// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using Economicon.Core;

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
    /// report written by one build is never read as if it came from another.
    /// </summary>
    internal const int FormatVersion = 1;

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
    private readonly string _engineBuild;
    private readonly ArrayBufferWriter<byte> _rendered;
    private readonly Utf8JsonWriter _json;

    /// <summary>
    /// Takes the one thing the manifest asks the run for as it is written: <paramref name="tickReached"/>,
    /// the tick the simulation had reached.
    /// </summary>
    internal CrashManifest(Func<long> tickReached)
    {
        _tickReached = tickReached;
        _engineBuild = BuildOfThisEngine();
        _rendered = new ArrayBufferWriter<byte>(BufferBytes);
        _json = new Utf8JsonWriter(
            _rendered,

            // Indented and relaxed escaping, as the engine's own schema files are written
            // (Economicon.Cli.SchemaFiles): the owner opens this file and reads it, and the default encoder
            // turns the characters a version string and a stack trace are full of into escapes nobody reads.
            new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    /// <summary>
    /// Renders one manifest and answers the bytes of it. They are the buffer's own, good until the next
    /// manifest is rendered into it.
    /// </summary>
    internal ReadOnlySpan<byte> Render(
        CrashedRun run, string thread, Exception error, RecentLogCopy? log, CommandLogCopy? commands)
    {
        // The buffer outlives one report: a guard holds one of these, and whatever a report left in it is
        // not part of the next one.
        _rendered.ResetWrittenCount();
        _json.Reset();
        _json.WriteStartObject();
        _json.WriteNumber("formatVersion", FormatVersion);
        _json.WriteStartObject("engine");
        _json.WriteString("name", EngineInfo.Name);
        _json.WriteString("build", _engineBuild);
        _json.WriteNumber("contractVersion", EngineInfo.ContractVersion);
        _json.WriteNumber("simulationVersion", EngineInfo.SimulationVersion);
        _json.WriteEndObject();
        _json.WriteString("game", run.Facts.Game);
        _json.WriteString("thread", thread);
        WriteTick(_json);
        WriteVersions(_json, "mods", run.Facts.Mods);
        WriteVersions(_json, "packs", run.Facts.Packs);
        _json.WriteString("contentFingerprint", run.Facts.ContentFingerprint);
        WriteMachine(_json, run.Machine);
        _json.WriteString("lastGoodSave", run.LastGoodSave);
        WriteRecentLog(_json, log);
        WriteCommandLog(_json, commands);
        _json.WritePropertyName("error");
        WriteError(_json, error, InnerErrorDepth);
        _json.WriteEndObject();
        _json.Flush();
        return _rendered.WrittenSpan;
    }

    public void Dispose() => _json.Dispose();

    // The version stamped on the engine's own assembly. No version is set in this repo, so it reads as the
    // SDK's default followed by the commit the build came from (source link adds that), which is what a
    // report needs to be matched to a build. Read here, while the process is still well, and never after.
    private static string BuildOfThisEngine() =>
        typeof(CrashManifest).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
        ?? "unknown";

    private static void WriteVersions(Utf8JsonWriter json, string name, ImmutableArray<VersionedId> loaded)
    {
        json.WriteStartArray(name);

        // IsDefaultOrEmpty, not Count: a caller that handed over an array it never made would otherwise take
        // the report down with it, and the manifest is the last thing this process writes.
        if (!loaded.IsDefaultOrEmpty)
        {
            foreach (var one in loaded)
            {
                json.WriteStartObject();
                json.WriteString("id", one.Id);
                json.WriteString("version", one.Version);
                json.WriteEndObject();
            }
        }

        json.WriteEndArray();
    }

    private static void WriteError(Utf8JsonWriter json, Exception error, int depth)
    {
        json.WriteStartObject();
        json.WriteString("type", error.GetType().FullName);
        json.WriteString("message", error.Message);
        json.WriteString("stack", error.StackTrace);

        var inner = InnerErrorsOf(error);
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

    // A faulted task hands every failure over as one AggregateException; everything else has at most one.
    private static ReadOnlyCollection<Exception> InnerErrorsOf(Exception error) => error switch
    {
        AggregateException many => many.InnerExceptions,
        { InnerException: { } one } => new ReadOnlyCollection<Exception>([one]),
        _ => ReadOnlyCollection<Exception>.Empty,
    };

    private static void WriteCommandLog(Utf8JsonWriter json, CommandLogCopy? copy)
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
            json.WriteString("notCopied", reason);
        }
        else
        {
            json.WriteString("file", CrashReport.CommandLogFileName);
            json.WriteNumber("bytes", commands.Bytes);
        }

        json.WriteEndObject();
    }

    private static void WriteRecentLog(Utf8JsonWriter json, RecentLogCopy? copy)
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
            json.WriteString("notWritten", log.NotWritten);
            json.WriteEndObject();
            return;
        }

        json.WriteString("file", CrashReport.LogFileName);
        json.WriteNumber("firstLine", lines.FirstLine);
        json.WriteNumber("lastLine", lines.LastLine);
        json.WriteNumber("linesNotKept", lines.LinesNotKept);
        json.WriteEndObject();
    }

    private static void WriteMachine(Utf8JsonWriter json, MachineFacts machine)
    {
        json.WriteStartObject("machine");
        json.WriteString("system", machine.System);
        json.WriteString("processor", machine.Processor);
        json.WriteString("memory", machine.Memory);
        json.WriteString("graphicsDevice", machine.GraphicsDevice);
        json.WriteString("graphicsDriver", machine.GraphicsDriver);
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
