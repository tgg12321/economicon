// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using SampleBasePack;

namespace Economicon.Cli;

/// <content>What a pass of the report-flow scene counted, what it reports and what it finds wrong with itself.</content>
internal sealed partial class MomentReportLoad
{
    /// <summary>
    /// The memory the process still holds once the last file of the last report is closed, over what it held
    /// before the flow began. Read after a pass and never by a frame: it collects first, so the number is what
    /// the reports left behind and not what had yet to be collected
    /// (work/report-hotkey/goal.md, <c>Performance</c>).
    /// </summary>
    internal long MemoryStillHeld
    {
        get
        {
            if (_memoryStillHeld == 0)
            {
                _memoryStillHeld = GC.GetTotalMemory(forceFullCollection: true);
            }

            return _memoryStillHeld - _memoryHeldBeforeTheFlow;
        }
    }

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    internal string Produced =>
        FormattableString.Invariant(
            $"{this.ReportsPublished} of {Reports} reports published over {_frame} frames: evidence ready {Milliseconds(this.RequestToEvidenceReady)} ms after the press, the bundle {Milliseconds(this.SubmitToComplete)} ms after the submit, {_framesWhileTheWriteWasHeld} frames drawn while its completion was held");

    /// <summary>
    /// The whole numbers a pass leaves behind: each report's latencies, what the picture and the copy of the
    /// world cost, the bytes the background allocated and the memory still held, and the frames the hold was
    /// measured over (.claude/rules/visibility.md). Read after a pass, never by a frame.
    /// </summary>
    internal IReadOnlyDictionary<string, long> Counts()
    {
        var counts = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["framesRun"] = _frame,
            ["ticksASecond"] = _appliedRate,
            ["setupFrames"] = _setupFrames,
            ["framesOfTheFlow"] = _framesOfTheFlow,
            ["idleFrames"] = _idleFrames,
            ["reportsPublished"] = this.ReportsPublished,
            ["gridCells"] = _shape.GridCells,
            ["figuresDrawn"] = SampleSceneModule.DefaultFigures,
            ["visibleWindow"] = _shape.VisibleWindow ? 1 : 0,
            ["copyOfTheWorldMicroseconds"] = (long)_copyOfTheWorldTook.TotalMicroseconds,
            ["bytesTheCopyAllocatedOnTheSimulationThread"] = _bytesTheCopyAllocated,
            ["bytesTheSaveWroteInTheBackground"] = Interlocked.Read(ref _bytesTheSaveWrote),
            ["memoryStillHeldAfterTheLastFileClosed"] = this.MemoryStillHeld,
            ["frameThreadBytesOfIdleFrames"] = _bytesOfIdleFrames,
            ["frameThreadBytesOfFlowFrames"] = _bytesOfFlowFrames,

            // The one-time work a press would otherwise do in its own frame, and where it was done instead:
            // the frames that made a piece of it, what they allocated, and what was ready before the first
            // press (.claude/rules/visibility.md).
            ["oneTimePiecesMade"] = this.OneTimePiecesMade,
            ["oneTimePiecesBeforeTheFirstPress"] = this.OneTimePiecesBeforeTheFirstPress,
            ["framesThatPrepared"] = _framesThatPrepared,
            ["theBoxsDrawingWasWarmedBeforeTheFirstPress"] = _theBoxsDrawingWasWarmedBeforeTheFirstPress ? 1 : 0,
            ["theLongestPreparingFrameMicroseconds"] = (long)_theLongestPreparingFrame.TotalMicroseconds,
            ["theLongestPieceOfPreparationMicroseconds"] =
                (long)_moments.TheLongestPieceTookToMake.TotalMicroseconds,
            ["frameThreadBytesOfPreparingFrames"] = _bytesOfPreparingFrames,
            ["framesWhileCompletionWasHeld"] = _framesWhileTheWriteWasHeld,
            ["theHoldMicroseconds"] = (long)_theHoldTook.TotalMicroseconds,

            // What the judged times take out of the measured frames, so a reader sees how much of a window
            // was waiting rather than working: the GPU's wait on a hidden pass, and in a visible window the
            // screen's refresh on top of it, which is nearly the whole frame (.claude/rules/visibility.md).
            ["waitedForFramesInFlightMicroseconds"] =
                (long)(_pass?.WaitedForFramesInFlight ?? TimeSpan.Zero).TotalMicroseconds,
            ["waitedForTheWindowsNextImageMicroseconds"] =
                (long)(_pass?.WaitedForTheWindowsNextImage ?? TimeSpan.Zero).TotalMicroseconds,
            ["measuredCompletions"] = _pass?.Completions ?? 0,
        };

        this.AddEachReportsCounts(counts);
        return counts;
    }

    /// <summary>
    /// What the flow came to, as one JSON object: the stages the frames saw in order, each report's own
    /// latencies and outcome, and the times of the frames that ran while completion was held
    /// (.claude/rules/visibility.md). Built here and nowhere else, so no measured frame pays for it.
    /// </summary>
    internal string LastFrameJson
    {
        get
        {
            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _frame);
                writer.WriteNumber("shownTick", _host.Report.PublicationTick ?? -1);
                writer.WriteString("note", TheNoteItTypes);
                writer.WriteNumber("gridCells", _shape.GridCells);
                writer.WriteBoolean("visibleWindow", _shape.VisibleWindow);
                WriteTheReports(writer);
                WriteTheStages(writer);
                WriteTheHeldFrames(writer);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// What broke a promise no frame time shows: a report that was never published, a picture that took
    /// longer than the capture's own second, a hold the frames never ended, a stage that stood still, and an
    /// idle frame of the warmed report path that allocated a byte
    /// (work/report-hotkey/goal.md, <c>Performance</c>).
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        AddIf(
            this.ReportsPublished < Reports,
            $"{this.ReportsPublished} of {Reports} reports were published: {string.Join(", ", _howEachEnded.Select(ended => ended ?? "never ended"))}");
        for (var report = 0; report < Reports; report++)
        {
            AddIf(
                _theScreenshotTook[report] > TheScreenshotsBound,
                $"the {(report == TheHeldReport ? "held" : "plain")} report's picture took {Milliseconds(_theScreenshotTook[report])} ms to be written, over the {Milliseconds(TheScreenshotsBound)} ms the capture promises");

            // What the frame made and not what it took: a press that made a piece of its one-time work made
            // it where the player was watching, on a quiet PC and on a busy one alike (goal.md, Done when).
            AddIf(
                _thePressMadeForTheFirstTime[report] > 0,
                $"the {(report == TheHeldReport ? "held" : "plain")} report's press made {_thePressMadeForTheFirstTime[report]} pieces of its one-time work in the frame it was read in, where the frames before it should have made them");
        }

        AddIf(_aStageStoodStill, $"a stage of the flow stood still for longer than {LongestStage}");
        AddIf(
            _theHoldWasGivenUp,
            $"the held completion was given up after {Milliseconds(_theHoldTook)} ms with {_framesWhileTheWriteWasHeld} of the {_shape.FramesTheHoldWaitsFor} frames drawn");
        AddIf(
            _framesWhileTheWriteWasHeld < _shape.FramesTheHoldWaitsFor,
            $"only {_framesWhileTheWriteWasHeld} frames were drawn while the report's completion was held, of the {_shape.FramesTheHoldWaitsFor} the hold waits for");
        AddIf(
            _bytesOfIdleFrames > 0,
            $"the frames with no report collecting allocated {_bytesOfIdleFrames} bytes on the frame thread");
        AddIf(
            !_theBoxsDrawingWasWarmedBeforeTheFirstPress,
            $"what the note box is drawn through was made, or its draw list written, in the frame of the first press rather than before it");
        AddIf(
            this.OneTimePiecesBeforeTheFirstPress == 0,
            $"none of the one-time work a press needs was made before the first press, over the {_framesThatPrepared} frames that made any of it, so a press frame making none of it proves nothing");
        return faults;

        void AddIf(bool broken, FormattableString fault)
        {
            if (broken)
            {
                faults.Add(FormattableString.Invariant(fault));
            }
        }
    }

    // What each of the pass's reports left behind, keyed by which of the two it was: its latencies, what its
    // picture took, and the frame its press was read in with what that frame had to make for the first time.
    private void AddEachReportsCounts(Dictionary<string, long> counts)
    {
        for (var report = 0; report < Reports; report++)
        {
            var which = report == TheHeldReport ? "held" : "plain";
            counts[$"requestToEvidenceReadyMicroseconds.{which}"] =
                (long)_requestToEvidenceReady[report].TotalMicroseconds;
            counts[$"submitToCompleteMicroseconds.{which}"] = (long)_submitToComplete[report].TotalMicroseconds;
            counts[$"theScreenshotTookMicroseconds.{which}"] = (long)_theScreenshotTook[report].TotalMicroseconds;

            // In nanoseconds, because a part of a press is tens of microseconds once it has been prepared
            // and a count of microseconds would read zero for it.
            counts[$"thePressFrame.{which}"] = _thePressFrame[report];
            counts[$"thePressMadeForTheFirstTime.{which}"] = _thePressMadeForTheFirstTime[report];
            var parts = this.ThePressTookNanoseconds(report);
            for (var part = 0; part < parts.Length; part++)
            {
                counts[$"thePressNanoseconds.{ThePartNamed(TheZonesOfAPress[part])}.{which}"] = parts[part];
            }
        }
    }

    private static string Milliseconds(TimeSpan taken) =>
        taken.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture);

    private void WriteTheReports(Utf8JsonWriter writer)
    {
        writer.WriteStartArray("reports");
        for (var report = 0; report < Reports; report++)
        {
            writer.WriteStartObject();
            writer.WriteBoolean("completionWasHeld", report == TheHeldReport);
            writer.WriteString("ended", _howEachEnded[report] ?? "never ended");
            writer.WriteNumber(
                "requestToEvidenceReadyMilliseconds", _requestToEvidenceReady[report].TotalMilliseconds);
            writer.WriteNumber("submitToCompleteMilliseconds", _submitToComplete[report].TotalMilliseconds);
            writer.WriteNumber("theScreenshotTookMilliseconds", _theScreenshotTook[report].TotalMilliseconds);
            WriteThePress(writer, report);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // What the press of one report spent its frame on, part by part: the frame it was read in and what each
    // part of it took, which is where an agent reads why a press frame was slow (.claude/rules/visibility.md).
    private void WriteThePress(Utf8JsonWriter writer, int report)
    {
        writer.WriteStartObject("thePress");
        writer.WriteNumber("frame", _thePressFrame[report]);
        writer.WriteNumber("madeForTheFirstTime", _thePressMadeForTheFirstTime[report]);
        var parts = this.ThePressTookNanoseconds(report);
        for (var part = 0; part < parts.Length; part++)
        {
            writer.WriteNumber($"{ThePartNamed(TheZonesOfAPress[part])}Nanoseconds", parts[part]);
        }

        writer.WriteEndObject();
    }

    private void WriteTheStages(Utf8JsonWriter writer)
    {
        writer.WriteStartArray("stages");
        foreach (var stage in _stages)
        {
            writer.WriteStartObject();
            writer.WriteNumber("report", stage.Report);
            writer.WriteString("what", stage.What);
            writer.WriteNumber("afterMilliseconds", stage.After.TotalMilliseconds);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // Every frame that ran while the completion was held, with its own time: the count alone would not say
    // the frames kept their budget while the background wrote (goal.md, "Held background completion").
    private void WriteTheHeldFrames(Utf8JsonWriter writer)
    {
        writer.WriteStartObject("framesWhileCompletionWasHeld");
        writer.WriteNumber("count", _framesWhileTheWriteWasHeld);
        writer.WriteNumber("heldForMilliseconds", _theHoldTook.TotalMilliseconds);
        writer.WriteStartArray("microseconds");
        for (var frame = 0; frame < Math.Min(_framesWhileTheWriteWasHeld, _heldFrameMicroseconds.Length); frame++)
        {
            writer.WriteNumberValue(_heldFrameMicroseconds[frame]);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
