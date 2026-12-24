// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// The manifest a crash leaves behind: which engine wrote it and what the run had loaded, the kind of thread
/// the error was raised on, the tick the simulation had reached, and the error with the errors inside it.
/// Each crash gets a folder of its own under the reports folder, so nothing a run left is ever written over.
/// </summary>
/// <remarks>
/// <para>
/// One of these is made when the guard is installed, while the process is still well, and it holds everything
/// the write will need: the reports folder, the engine's own version text and the buffer the manifest is
/// written into. After the error nothing is gathered but the tick, and failing to get even that costs a line
/// of the report rather than the whole of it.
/// </para>
/// <para>
/// Written with <see cref="Utf8JsonWriter"/> and no serializer: the manifest is made in a process that is
/// already failing, so nothing here reflects over a type or runs a generated writer. The whole manifest is
/// rendered into the buffer before the file is made, so a report that could not be finished leaves no
/// half-written file for a reader to trip over.
/// </para>
/// </remarks>
internal sealed class CrashReport : IDisposable
{
    /// <summary>
    /// The shape of the manifest. A reader checks it first and raises it when a field moves or goes, so a
    /// report written by one build is never read as if it came from another.
    /// </summary>
    internal const int FormatVersion = 1;

    /// <summary>
    /// The manifest, at the top of the report folder. It is written last, after every other piece of
    /// evidence, so that a folder holding one is a report that was finished: a reader that finds none knows
    /// the run died before it could say what it had left.
    /// </summary>
    internal const string FileName = "crash.json";

    /// <summary>
    /// The run's most recent log lines, beside the manifest, in the JSON Lines a run's own log is written in,
    /// so that every tool that reads a log reads this one too.
    /// </summary>
    internal const string LogFileName = "log.jsonl";

    /// <summary>
    /// A copy of the command log of a run that was recording, under the name a run folder keeps it under
    /// (<c>Economicon.Cli.RunFiles</c>): a report holds its own copy, so that it can be moved or sent whole
    /// and the run folder it came from can go.
    /// </summary>
    internal const string CommandLogFileName = "commands.ecmd";

    /// <summary>
    /// How many errors deep a chain is written. Errors that refer to each other would otherwise be written
    /// until the disk was full, and a report an agent or the owner reads has to stay readable; what is left
    /// out is counted, never dropped silently.
    /// </summary>
    internal const int InnerErrorDepth = 8;

    // Six hex digits, as a run folder is named (Economicon.Cli.RunFolder): two crashes in the same second -
    // this process's and another's - still get folders of their own, with nothing for them to agree on.
    private const int RandomIdDigits = 6;

    // Enough for a manifest with a deep chain of errors and a long pack list. The buffer grows if a report
    // needs more, which allocates: the size is here so that the usual report never has to.
    private const int BufferBytes = 64 * 1024;

    /// <summary>What the manifest says where a step was abandoned for taking longer than its share.</summary>
    internal const string TookTooLong = "it took longer than a report may spend on it";

    private readonly string _reportsFolder;
    private readonly TimeProvider _time;
    private readonly Func<long> _tickReached;
    private readonly RecentLines? _recentLog;
    private readonly ReportTimeLimit _limit;
    private readonly string _engineBuild;
    private readonly ArrayBufferWriter<byte> _manifest;
    private readonly Utf8JsonWriter _json;

    /// <summary>
    /// Takes everything a report needs that a dying process cannot be asked for.
    /// <paramref name="reportsFolder"/> is where each crash gets a folder of its own, made when one is
    /// needed; <paramref name="tickReached"/> is asked, as the report is written, for the tick the simulation
    /// had reached.
    /// </summary>
    internal CrashReport(
        string reportsFolder,
        TimeProvider time,
        Func<long> tickReached,
        RecentLines? recentLog,
        ReportTimeLimit limit)
    {
        _reportsFolder = reportsFolder;
        _time = time;
        _tickReached = tickReached;
        _recentLog = recentLog;
        _limit = limit;
        _engineBuild = BuildOfThisEngine();
        _manifest = new ArrayBufferWriter<byte>(BufferBytes);
        _json = new Utf8JsonWriter(
            _manifest,

            // Indented and relaxed escaping, as the engine's own schema files are written
            // (Economicon.Cli.SchemaFiles): the owner opens this file and reads it, and the default encoder
            // turns the characters a version string and a stack trace are full of into escapes nobody reads.
            new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    /// <summary>
    /// Writes one report under the reports folder and answers the folder it made.
    /// </summary>
    /// <exception cref="IOException">The folder cannot be made or written in.</exception>
    internal string Write(CrashedRun run, string thread, Exception error)
    {
        var stamped = _time.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var id = $"crash-{stamped}-{RandomNumberGenerator.GetHexString(RandomIdDigits, lowercase: true)}";
        var folder = Directory.CreateDirectory(Path.Combine(_reportsFolder, id)).FullName;

        // The evidence first and the manifest last, so that the manifest can say what each piece came to and
        // its presence means the report was finished (see FileName).
        var log = WriteTheRecentLog(folder);
        var commands = CopyTheCommandLog(folder, run.CommandLog);
        Render(run, thread, error, log, commands);

        // CreateNew, not Create: a folder of this name that somehow already held a report holds a crash
        // somebody has not read yet, and the error of failing to write this one is better than losing that.
        using var file = new FileStream(Path.Combine(folder, FileName), FileMode.CreateNew, FileAccess.Write);
        file.Write(_manifest.WrittenSpan);
        return folder;
    }

    public void Dispose() => _json.Dispose();

    // The version stamped on the engine's own assembly. No version is set in this repo, so it reads as the
    // SDK's default followed by the commit the build came from (source link adds that), which is what a
    // report needs to be matched to a build. Read here, while the process is still well, and never after.
    private static string BuildOfThisEngine() =>
        typeof(CrashReport).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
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

    /// <summary>
    /// The lines the run's log kept in memory, written beside the manifest. None at all where the run kept
    /// none; otherwise the lines or the reason they are not here - a thread that is still logging held the
    /// ring for longer than the report may wait, or the file would not be written. The lines are evidence,
    /// never a reason for the report itself to be late or missing (goal.md).
    /// </summary>
    private RecentLogCopy? WriteTheRecentLog(string folder)
    {
        if (_recentLog is null)
        {
            return null;
        }

        var path = Path.Combine(folder, LogFileName);
        try
        {
            RecentLinesKept? kept;
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                kept = _recentLog.TryCopyTo(file, _limit.RecentLog);
            }

            if (kept is not { } lines)
            {
                File.Delete(path);
                return new RecentLogCopy(Kept: null, TookTooLong);
            }

            return new RecentLogCopy(lines, NotWritten: null);
        }
        catch (Exception failed)
        {
            // The top of the log's own step: a disk with nothing left on it, a folder that has gone - the
            // log costs its own lines and the report is still worth writing (see FileName).
            Delete(path);
            return new RecentLogCopy(Kept: null, failed.Message);
        }
    }

    /// <summary>
    /// The commands the run recorded, copied into the report so that a replay can reach the same error. It
    /// runs on a thread of its own with its own share of the limit: the flush is the run's own code and may
    /// wait on a writer that will never run again, and the file may be large. Past its share the commands
    /// are given up and the manifest says so, which is what a reader goes by - a file the abandoned thread
    /// is still writing is not one the manifest names.
    /// </summary>
    private CommandLogCopy? CopyTheCommandLog(string folder, CommandLogBeingWritten? recording)
    {
        if (recording is null)
        {
            return null;
        }

        var path = Path.Combine(folder, CommandLogFileName);
        var copy = new CommandLogCopy(Bytes: 0, TookTooLong);
        try
        {
            var copying = new Thread(() => copy = TheCommandsCopiedTo(path, recording))
            {
                Name = "Crash report commands",
                IsBackground = true,
            };
            copying.Start();
            return copying.Join(_limit.CommandLog) ? copy : new CommandLogCopy(Bytes: 0, TookTooLong);
        }
        catch (Exception failed)
        {
            // There was not enough left to start the copy at all: no memory for a thread. The commands cost
            // the replay and never the report.
            return new CommandLogCopy(Bytes: 0, failed.Message);
        }
    }

    // The writer's buffer is put in the file first: the command that brought the run down is in it, and a
    // replay without that command stops before the failure it is meant to reach.
    private static CommandLogCopy TheCommandsCopiedTo(string path, CommandLogBeingWritten recording)
    {
        try
        {
            recording.Flush();

            // Shared for writing and for deletion: the run still holds this file open, and a copy that
            // demanded the file to itself would fail on every run that was actually recording.
            using var from = new FileStream(
                recording.Path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var to = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            from.CopyTo(to);
            return new CommandLogCopy(to.Length, NotCopied: null);
        }
        catch (Exception failed)
        {
            // The top of the commands' own thread: a command log that could not be flushed or copied - a
            // full disk, a file the run had already closed - costs the replay and not the report, and the
            // manifest says why rather than leaving a reader to guess (see FileName).
            Delete(path);
            return new CommandLogCopy(Bytes: 0, failed.Message);
        }
    }

    // A half-copied file left where the copy failed. Nothing is left to do about one that will not go: the
    // manifest says the command log was not copied either way, and the report is still worth writing.
    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }
    }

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
            json.WriteString("file", CommandLogFileName);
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

        json.WriteString("file", LogFileName);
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

    private void Render(
        CrashedRun run, string thread, Exception error, RecentLogCopy? log, CommandLogCopy? commands)
    {
        // The buffer outlives one report: a guard holds one of these, and whatever a report left in it is
        // not part of the next one.
        _manifest.ResetWrittenCount();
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
