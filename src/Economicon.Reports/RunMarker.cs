// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Economicon.Reports;

/// <summary>
/// What a run leaves on disk while it is running, so that a crash no code can catch - a native fault, a kill,
/// a power cut - is still noticed by the next start. A start writes one and a normal exit removes it; a start
/// that finds one belonging to a run that is gone knows that run did not end properly.
/// </summary>
/// <remarks>
/// It holds what the report of such a run is made of, because the run is no longer there to be asked: what it
/// had loaded, the machine it was on, the engine it was running, where its log was written and the save it
/// could be sent back to. Those change while a run goes on, so the marker is written again whenever they do
/// (<see cref="RunMarkerFile"/>).
/// </remarks>
internal sealed record RunMarker
{
    /// <summary>
    /// The shape of the marker. A start reads it first and leaves alone anything of another shape: a reports
    /// folder a game named may be shared, and a file this build cannot read is not a crash it may report.
    /// </summary>
    internal const int FormatVersion = 1;

    /// <summary>
    /// How far apart two readings of one process's start time may be and still be the same process. Both
    /// readings come from the operating system's own answer, so they agree; the allowance is for what the
    /// text in between keeps of it, and it is far shorter than the time in which a process id is given out
    /// again.
    /// </summary>
    private static readonly TimeSpan SameProcess = TimeSpan.FromSeconds(2);

    // Read once: none of the three changes while a process runs, and a run publishes itself again whenever a
    // save or a mod changes what its report would hold - which is no place to ask the operating system
    // anything or to hash anything again.
    private static readonly int ThisProcess = Environment.ProcessId;
    private static readonly DateTimeOffset ThisProcessStarted = StartOfThisProcess();
    private static readonly string ThisMachine = FingerprintOf(Environment.MachineName);

    private const string FormatVersion_ = "formatVersion";
    private const string MachineFingerprint_ = "machineFingerprint";
    private const string ProcessId_ = "processId";
    private const string ProcessStartedAt_ = "processStartedAt";
    private const string Engine_ = "engine";
    private const string LogFile_ = "logFile";
    private const string LastGoodSave_ = "lastGoodSave";
    private const string Report_ = "report";

    /// <summary>The process the run was, which says whether that run is still going.</summary>
    internal required int ProcessId { get; init; }

    /// <summary>
    /// When that process started. A process id is given out again once the process it named is gone, so the
    /// id alone would make a run that has long since ended look alive.
    /// </summary>
    internal required DateTimeOffset ProcessStartedAt { get; init; }

    /// <summary>
    /// The machine the run was on, as a fingerprint and never its name: a reports folder may be shared or
    /// synchronised, and a process id from one machine means nothing on another.
    /// </summary>
    internal required string MachineFingerprint { get; init; }

    /// <summary>The engine the run was running, which its report names.</summary>
    internal required EngineBuild Engine { get; init; }

    /// <summary>What the run had loaded when the marker was last written.</summary>
    internal required CrashFacts Facts { get; init; }

    /// <summary>The machine the run was on, as its report names it.</summary>
    internal MachineFacts Machine { get; init; } = new();

    /// <summary>
    /// The file the run was writing its log to, whose end its report holds. None where the run kept its log
    /// in memory alone, which leaves a report of a run that did not end with no log at all - nothing in
    /// memory outlives a process that was killed.
    /// </summary>
    internal string? LogFile { get; init; }

    /// <summary>The last save written from a world that had not faulted, or none.</summary>
    internal string? LastGoodSave { get; init; }

    /// <summary>
    /// The folder the run's own crash report went in, where the run crashed and reported itself before it
    /// ended. None while a run is going: a marker then is what the next start makes a report from, while one
    /// naming a report belongs to a run whose report is already written and only has to be offered
    /// (<see cref="MarkersLeftBehind"/>).
    /// </summary>
    internal string? Report { get; init; }

    /// <summary>
    /// A marker for this process as <paramref name="run"/> stands now, writing its log to
    /// <paramref name="logFile"/>.
    /// </summary>
    internal static RunMarker OfThisRun(CrashedRun run, string? logFile) => new()
    {
        ProcessId = ThisProcess,
        ProcessStartedAt = ThisProcessStarted,
        MachineFingerprint = ThisMachine,
        Engine = EngineBuild.OfThisEngine(),
        Facts = run.Facts,
        Machine = run.Machine,
        LogFile = logFile,
        LastGoodSave = run.LastGoodSave,
    };

    /// <summary>
    /// This machine, as a marker names it: the first half of a hash of its name. A report is a file the owner
    /// may send on and the marker sits in the folder reports go in, so nothing here is the name itself
    /// (goal.md, "Private by default"); half a SHA-256 is far more than enough to tell two PCs apart.
    /// </summary>
    internal static string FingerprintOfThisMachine() => ThisMachine;

    private static string FingerprintOf(string machineName)
    {
        const int Digits = 32;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(machineName)))[..Digits];
    }

    /// <summary>Writes the marker to <paramref name="file"/>, whole, as one object.</summary>
    internal void RenderTo(Stream file)
    {
        using var json = new Utf8JsonWriter(file, ReportJson.Options);
        json.WriteStartObject();
        json.WriteNumber(FormatVersion_, FormatVersion);
        json.WriteString(MachineFingerprint_, MachineFingerprint);
        json.WriteNumber(ProcessId_, ProcessId);
        json.WriteString(
            ProcessStartedAt_, ProcessStartedAt.ToString("O", CultureInfo.InvariantCulture));

        // Nothing replaced: the marker is this engine's own working file rather than a report, it goes when
        // the run ends properly, and the next start has to be able to open the log and the save it names.
        // What a report of such a run says is replaced where that report is written.
        var nothing = PrivateText.NothingToReplace();
        Engine.WriteTo(json, Engine_, nothing);
        ReportJson.WriteFacts(json, Facts, nothing);
        ReportJson.WriteMachine(json, Machine, nothing);
        json.WriteString(LogFile_, LogFile);
        json.WriteString(LastGoodSave_, LastGoodSave);
        json.WriteString(Report_, Report);
        json.WriteEndObject();
        json.Flush();
    }

    /// <summary>
    /// The marker <paramref name="written"/> holds, or none where it holds no marker of this shape: a file
    /// of another build's format, of another program, or half a file left by a run that died as it wrote.
    /// </summary>
    internal static RunMarker? Parse(ReadOnlySpan<byte> written)
    {
        JsonDocument? parsed;
        try
        {
            var reader = new Utf8JsonReader(written);
            if (!JsonDocument.TryParseValue(ref reader, out parsed))
            {
                return null;
            }
        }
        catch (JsonException)
        {
            // Not JSON at all: a file somebody else left in the folder, or one cut short by the kill this
            // marker is here to notice.
            return null;
        }

        using (parsed)
        {
            return MarkerIn(parsed.RootElement);
        }
    }

    /// <summary>
    /// Whether the run this marker belongs to is still going: true where that process is still there and
    /// started when the marker says, false where it is gone or its id has been given out again, and none
    /// where this process may not ask - claiming a live run's marker would report a crash that never was.
    /// </summary>
    internal bool? IsStillRunning()
    {
        try
        {
            using var process = Process.GetProcessById(ProcessId);
            var started = new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero);
            return (started - ProcessStartedAt).Duration() <= SameProcess;
        }
        catch (ArgumentException)
        {
            // No process has that id any more: the run is gone (Process.GetProcessById).
            return false;
        }
        catch (InvalidOperationException)
        {
            // It ended between being found and being asked, which is the same answer.
            return false;
        }
        catch (Exception)
        {
            // The top of one question about another process: a process this one may not look into - an id
            // given out again to the system's own - cannot be called gone, because a report of a crash that
            // never happened is worse than none (see the summary).
            return null;
        }
    }

    private static RunMarker? MarkerIn(JsonElement written)
    {
        if (written.ValueKind is not JsonValueKind.Object
            || ReportJson.NumberIn(written, FormatVersion_) != FormatVersion
            || ReportJson.NumberIn(written, ProcessId_) is not { } processId
            || ReportJson.TextIn(written, MachineFingerprint_) is not { } fingerprint
            || ReportJson.TextIn(written, ProcessStartedAt_) is not { } startedAt
            || !DateTimeOffset.TryParse(
                startedAt,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var started)
            || !written.TryGetProperty(Engine_, out var engine)
            || EngineBuild.In(engine) is not { } build)
        {
            return null;
        }

        return new RunMarker
        {
            ProcessId = processId,
            ProcessStartedAt = started,
            MachineFingerprint = fingerprint,
            Engine = build,
            Facts = ReportJson.FactsIn(written),
            Machine = ReportJson.MachineIn(written),
            LogFile = ReportJson.TextIn(written, LogFile_),
            LastGoodSave = ReportJson.TextIn(written, LastGoodSave_),
            Report = ReportJson.TextIn(written, Report_),
        };
    }

    // The operating system's own answer, which a later start compares with what it reads for that id then.
    private static DateTimeOffset StartOfThisProcess()
    {
        using var process = Process.GetCurrentProcess();
        return new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero);
    }
}
