// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Moments;
using Economicon.Persistence;
using Economicon.Platform;
using Economicon.Reports;

namespace Economicon.Cli;

/// <summary>
/// The report flow a player's own press takes, driven one step a frame so that every frame between the steps
/// is a measured frame: the key the report's pack bound, the wait for the evidence, the note typed as the
/// system sends typed text, the box's submit control clicked, and the wait for the bundle. Two reports a
/// pass; the second holds its save's own write until the frames that ran meanwhile have been counted.
/// </summary>
/// <remarks>
/// Every step is taken between two frames, where the bench times nothing: a press, a typed note and a click
/// are the player's and not the game's frame, which is what keeps the typing out of both latencies the row
/// reports (<c>PresentationSuite.InputFrameScenario</c>).
/// </remarks>
internal sealed partial class MomentReportLoad
{
    /// <summary>The report whose background completion is held, which is the second of the pass.</summary>
    internal const int TheHeldReport = 1;

    // How long the report thread waits inside the scene's own write before giving the hold up. Only ever
    // reached by a frame thread that has stopped drawing, which then faults rather than passing quietly; the
    // hold itself is the handful of milliseconds FramesTheHoldWaitsFor frames take.
    private static readonly TimeSpan LongestHold = TimeSpan.FromSeconds(2);

    // How long a stage of the flow may stand still before the pass gives it up, far past a capture's own
    // second and a save of a million-row world.
    private static readonly TimeSpan LongestStage = TimeSpan.FromSeconds(30);

    // The frames the hold counts the times of, which is every frame it waits for and room over: a count past
    // this would mean the hold never ended, which faults.
    private readonly long[] _heldFrameMicroseconds;

    // Each report's own latencies: the press to its evidence being ready, the submit to its bundle being
    // closed, and the upper bound the frames put on its picture being written.
    private readonly TimeSpan[] _requestToEvidenceReady = new TimeSpan[Reports];
    private readonly TimeSpan[] _submitToComplete = new TimeSpan[Reports];
    private readonly TimeSpan[] _theScreenshotTook = new TimeSpan[Reports];
    private readonly string?[] _howEachEnded = new string?[Reports];

    // The stages of the flow in the order the frames saw them happen, with how long after the press each was:
    // sized once, so appending to it on a flow frame writes nothing on the heap.
    private readonly List<StageOfTheFlow> _stages = new(Reports * 7);

    // Let go by the frame thread once it has counted the frames the hold waits for, and by Dispose for a pass
    // that is cut short while the report thread is still inside the scene's own write.
    private readonly ManualResetEventSlim _letTheWriteGo = new(false);

    // Read at the start of a pass out of the host's own bindings, which the report's pack loaded it into.
    private Key _reportKey;
    private StepOfTheFlow _step = StepOfTheFlow.BeforeTheFlow;
    private MomentBeingCollected? _theRequest;

    private long _askedAt;
    private long _submittedAt;
    private long _stepBeganAt;
    private long _lastFrameAt;
    private int _framesWhileTheWriteWasHeld;
    private int _framesOfTheFlow;
    private int _idleFrames;
    private long _bytesBeforeTheFrame;
    private long _bytesOfIdleFrames;
    private long _bytesOfFlowFrames;
    private long _bytesOfPreparingFrames;
    private long _bytesTheCopyAllocated;
    private long _bytesTheSaveWrote;
    private long _memoryHeldBeforeTheFlow;
    private long _memoryStillHeld;
    private TimeSpan _copyOfTheWorldTook;
    private TimeSpan _theHoldTook;
    private bool _theHoldWasGivenUp;
    private bool _aStageStoodStill;

    // Written by the report thread and read by the frame thread: the frames count themselves while the write
    // is held, and the wait for the evidence only looks for the copy to be let go once the save is written.
    private volatile bool _holdingTheWrite;
    private volatile bool _theSaveWasWritten;

    // Written by the frame thread as each report ends and read by the report thread inside the save's own
    // write, which is what tells that write whether it is the held report's.
    private volatile int _reportBeingCollected;

    /// <summary>Whether the flow still has a report to collect, which is what holds the window open.</summary>
    internal bool TheFlowIsStillRunning => _step != StepOfTheFlow.Done;

    /// <summary>The reports of this pass whose bundle was published.</summary>
    internal int ReportsPublished =>
        _howEachEnded.Count(ended => string.Equals(ended, nameof(HowAMomentEnded.Published), StringComparison.Ordinal));

    /// <summary>How long the first report took from its press to its evidence being ready.</summary>
    internal TimeSpan RequestToEvidenceReady => _requestToEvidenceReady[0];

    /// <summary>How long the first report took from its submit to its bundle being closed.</summary>
    internal TimeSpan SubmitToComplete => _submitToComplete[0];

    /// <summary>The upper bound the frames put on the first report's picture being written.</summary>
    internal TimeSpan TheScreenshotTook => _theScreenshotTook[0];

    /// <summary>The frames that ran while the second report's background completion was held.</summary>
    internal int FramesWhileTheWriteWasHeld => _framesWhileTheWriteWasHeld;

    /// <summary>How long the scene held that completion for.</summary>
    internal TimeSpan TheHoldTook => _theHoldTook;

    /// <summary>The measured frames with no report collecting: the warmed idle report path.</summary>
    internal int IdleFrames => _idleFrames;

    /// <summary>The bytes those frames allocated on the frame thread, which must be none.</summary>
    internal long BytesOfIdleFrames => _bytesOfIdleFrames;

    /// <summary>
    /// The bytes the measured frames that made a piece of that one-time work allocated on the frame thread.
    /// They are the preparation and not the warmed idle path: making a thread or a buffer allocates by
    /// definition, and what the path costs once it is warm is what the idle frames say.
    /// </summary>
    internal long BytesOfPreparingFrames => _bytesOfPreparingFrames;

    /// <summary>Whether the hold was given up before the frames it waits for had been drawn.</summary>
    internal bool TheHoldWasGivenUp => _theHoldWasGivenUp;

    /// <summary>The times of the frames that ran while the completion was held, in microseconds.</summary>
    internal ReadOnlySpan<long> TheHeldFramesMicroseconds =>
        _heldFrameMicroseconds.AsSpan(0, Math.Min(_framesWhileTheWriteWasHeld, _heldFrameMicroseconds.Length));

    /// <summary>The stages the frames saw, in the order they happened.</summary>
    internal IReadOnlyList<StageOfTheFlow> Stages => _stages;

    // One step of the flow, taken between two frames. Each step gets a frame of its own, so what a press, a
    // typed note or a click costs is in that frame's own time and not folded into the step before it.
    private void TakeTheNextStepOfTheFlow()
    {
        if (_frame < _shape.WarmUpFrames + _shape.FramesBeforeTheFirstPress || _step == StepOfTheFlow.Done)
        {
            return;
        }

        if (_step != StepOfTheFlow.BeforeTheFlow && Stopwatch.GetElapsedTime(_stepBeganAt) > LongestStage)
        {
            _aStageStoodStill = true;
            _step = StepOfTheFlow.Done;
            return;
        }

        _framesOfTheFlow++;
        switch (_step)
        {
            case StepOfTheFlow.BeforeTheFlow:
                AskForTheReport();
                break;
            case StepOfTheFlow.LetTheKeyGo:
                LetTheKeyGo();
                break;
            case StepOfTheFlow.WaitForTheEvidence:
                WaitForTheEvidence();
                break;
            case StepOfTheFlow.TypeTheNote:
                TypeTheNote();
                break;
            case StepOfTheFlow.PointAtSubmit:
                PointAtSubmit();
                break;
            case StepOfTheFlow.PressSubmit:
                PressSubmit();
                break;
            case StepOfTheFlow.LetSubmitGo:
                LetSubmitGo();
                break;
            default:
                WaitForTheBundle();
                break;
        }
    }

    // The press itself, and the moment both latencies are measured from. The key is the pack's: which one it
    // is stays data, as it is for a player and a mod (MomentReporting.ReportAction).
    private void AskForTheReport()
    {
        _askedAt = Stopwatch.GetTimestamp();
        _stepBeganAt = _askedAt;
        _theSaveWasWritten = false;
        RecordWhatThePressSpendsItsFrameOn();
        _host.Injection.PressKey(_reportKey);
        Reached("the press");
        _step = StepOfTheFlow.LetTheKeyGo;
    }

    // The frame just drawn read the press, so the box is up and the request is the one every stage is told
    // to. A press that opened no box ends the flow, and the pass faults on the report it never collected.
    private void LetTheKeyGo()
    {
        _host.Injection.ReleaseKey(_reportKey);
        _theRequest = _moments.Collecting;
        if (_theRequest is null)
        {
            _step = StepOfTheFlow.Done;
            return;
        }

        Reached("the request");
        _step = StepOfTheFlow.WaitForTheEvidence;
    }

    // The evidence is ready once the save has been written and the request has let the copy of the world go,
    // which is the last thing CollectTheEvidence does. The picture is bounded by the frames: the capture
    // writes its PNG on its own thread, and the first frame that finds none in flight is the latest it can
    // have been closed.
    private void WaitForTheEvidence()
    {
        if (_theScreenshotTook[_reportBeingCollected] == TimeSpan.Zero && _host.PicturesBeingWritten == 0)
        {
            _theScreenshotTook[_reportBeingCollected] = Stopwatch.GetElapsedTime(_askedAt);
            Reached("the picture");
        }

        if (!_theSaveWasWritten || _theRequest!.HoldsTheCopyOfTheWorld)
        {
            return;
        }

        _requestToEvidenceReady[_reportBeingCollected] = Stopwatch.GetElapsedTime(_askedAt);
        Reached("the evidence");
        _stepBeganAt = Stopwatch.GetTimestamp();
        _step = StepOfTheFlow.TypeTheNote;
    }

    // The note as the system sends typed text, which is the only place a note's characters come from: the
    // physical keys the bindings name say nothing about the letter a layout puts on them.
    private void TypeTheNote()
    {
        _host.Injection.TypeText(TheNoteItTypes);
        Reached("the note");
        _step = StepOfTheFlow.PointAtSubmit;
    }

    private void PointAtSubmit()
    {
        var (x, y) = TheMiddleOfSubmit();
        _host.Injection.MoveMouse(x, y, 0, 0);
        _step = StepOfTheFlow.PressSubmit;
    }

    // The click, and the moment the second latency is measured from: the frame that reads it is the frame the
    // note is submitted in, so this bound holds that frame inside the time it reports.
    private void PressSubmit()
    {
        var (x, y) = TheMiddleOfSubmit();
        _submittedAt = Stopwatch.GetTimestamp();
        _stepBeganAt = _submittedAt;
        _host.Injection.PressMouseButton(MouseButton.Left, x, y);
        Reached("the submit");
        _step = StepOfTheFlow.LetSubmitGo;
    }

    private void LetSubmitGo()
    {
        var (x, y) = TheMiddleOfSubmit();
        _host.Injection.ReleaseMouseButton(MouseButton.Left, x, y);
        _step = StepOfTheFlow.WaitForTheBundle;
    }

    // The bundle is closed once the report surface has taken what became of the request, which it does on the
    // frame thread: every file of a published report is written and closed by then.
    private void WaitForTheBundle()
    {
        if (_moments.TheReport is not { Ended: { } ended })
        {
            return;
        }

        _submitToComplete[_reportBeingCollected] = Stopwatch.GetElapsedTime(_submittedAt);
        _howEachEnded[_reportBeingCollected] = ended.ToString();
        Reached("the bundle");
        _reportBeingCollected++;
        _theRequest = null;
        _step = _reportBeingCollected < Reports ? StepOfTheFlow.BeforeTheFlow : StepOfTheFlow.Done;
    }

    private (float X, float Y) TheMiddleOfSubmit()
    {
        var (x, y, width, height) = _moments.WhereTheBoxsControlIs(NoteBox.Submit);
        return (x + (width / 2), y + (height / 2));
    }

    private void Reached(string stage) =>
        _stages.Add(new StageOfTheFlow(_reportBeingCollected, stage, Stopwatch.GetElapsedTime(_askedAt)));

    // The save of the moment, written on the report's own thread. The held report waits here until the frame
    // thread has counted the frames that ran meanwhile, which is how the promise that drawing never waits for
    // background completion is measured (work/report-hotkey/goal.md, "Held background completion").
    private void WriteTheSave(Stream to, SaveContents contents)
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        if (_reportBeingCollected == TheHeldReport)
        {
            HoldUntilTheFramesHaveBeenCounted();
        }

        SaveWriter.Write(to, contents);
        Interlocked.Add(ref _bytesTheSaveWrote, GC.GetAllocatedBytesForCurrentThread() - bytes);
        _theSaveWasWritten = true;
    }

    private void HoldUntilTheFramesHaveBeenCounted()
    {
        var began = Stopwatch.GetTimestamp();
        _holdingTheWrite = true;
        _theHoldWasGivenUp = !_letTheWriteGo.Wait(LongestHold);
        _holdingTheWrite = false;
        _theHoldTook = Stopwatch.GetElapsedTime(began);
    }

    private void ReleaseTheHold() => _letTheWriteGo.Set();

    // What one frame of the pass counted: its own bytes, told apart by whether the flow was running in it,
    // and - while the write is held - the interval it took, which is the frames the hold is evidence of.
    private void CountThisFrame(long began)
    {
        if (_holdingTheWrite)
        {
            if (_framesWhileTheWriteWasHeld < _heldFrameMicroseconds.Length && _lastFrameAt != 0)
            {
                _heldFrameMicroseconds[_framesWhileTheWriteWasHeld] =
                    (long)Stopwatch.GetElapsedTime(_lastFrameAt, began).TotalMicroseconds;
            }

            if (++_framesWhileTheWriteWasHeld >= _shape.FramesTheHoldWaitsFor)
            {
                _letTheWriteGo.Set();
            }
        }

        _lastFrameAt = began;
        if (_frame <= _shape.WarmUpFrames)
        {
            return;
        }

        // A frame with no request collecting and the box closed is the warmed idle report path: every frame
        // of it still asks the report surface what it took of the frame, and none of them may allocate a byte
        // (work/report-hotkey/goal.md, "Warmed idle report path"). The flow's own frames open a box, type into
        // it and click it, which allocates by definition and is counted apart.
        var bytes = GC.GetAllocatedBytesForCurrentThread() - _bytesBeforeTheFrame;
        if (WhatThisFrameMade() > 0)
        {
            // A frame that made a piece of what a press needs is the preparation itself, not the warmed idle
            // path: a thread and a download buffer allocate by definition, and the promise is what the path
            // costs once they are made (work/moment-report-frame/goal.md, "Done when").
            _bytesOfPreparingFrames += bytes;
        }
        else if (_theRequest is null && !_moments.TheBoxIsOpen)
        {
            _idleFrames++;
            _bytesOfIdleFrames += bytes;
        }
        else
        {
            _bytesOfFlowFrames += bytes;
        }
    }

    /// <summary>One stage of the flow as a frame saw it happen, and how long after the press that was.</summary>
    internal readonly record struct StageOfTheFlow(int Report, string What, TimeSpan After);

    private enum StepOfTheFlow
    {
        BeforeTheFlow,
        LetTheKeyGo,
        WaitForTheEvidence,
        TypeTheNote,
        PointAtSubmit,
        PressSubmit,
        LetSubmitGo,
        WaitForTheBundle,
        Done,
    }
}
