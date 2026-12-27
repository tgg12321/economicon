// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Render;

namespace Economicon.Cli;

/// <content>
/// What one press of the report key spent its frame on, part by part, and what the frame spent outside the
/// press: the platform's events pumped, the request begun, the views read and the picture selected, the
/// capture begun, the box built and laid out, the copy of the world queued, the pointer reported over the
/// box and the window told text is being typed, inside the frame's three stages. The press is the only frame
/// of a report that does any work at all, so what a hitch of the flow is made of is read here and reported
/// beside the frame times (work/moment-report-frame/goal.md, <c>Done when</c>).
/// </content>
internal sealed partial class MomentReportLoad
{
    // The zones a press frame is read part by part from, in the order the frame closes them: the host's three
    // stages and the parts of its pump around the report surface's own (Economicon.Host.FrameZones,
    // Economicon.Moments.ReportZones), which is what accounts for a press frame whole rather than for the
    // press alone. Named here as the text a record carries: a part either of them renamed reports nothing,
    // which its own test shows, and this scene goes on reporting the parts it knows.
    private static readonly string[] TheZonesOfAPress =
    [
        "frame:pump",
        "frame:events",
        "report:begin",
        "report:picture",
        "report:capture",
        "report:box",
        "report:layout",
        "report:copy",
        "report:asked",
        "frame:text",
        "frame:views",
        "frame:submit",
    ];

    // Where the name of the surface that opened a zone ends: "report:" and "frame:" say which one it was,
    // which a reader of this row already knows, and the part is what follows.
    private const char TheEndOfTheSurfacesName = ':';

    // What each part of each report's press took, in nanoseconds: one row of parts a report.
    private readonly long[] _thePressTook = new long[Reports * TheZonesOfAPress.Length];

    // The frame each press was read in, which is the frame its parts were taken from.
    private readonly long[] _thePressFrame = new long[Reports];

    // The one-time pieces each press frame had to make, which is what says a press did work that happens once
    // a run where the player was watching. Zero is the promise; the clock is not, because a frame's time says
    // as much about the PC as about the press (MomentReporting.OneTimePiecesMade).
    private readonly long[] _thePressMadeForTheFirstTime = new long[Reports];

    // What the surface had made when the frame being drawn began, so what a frame made is the rise over it.
    private int _oneTimePiecesBeforeThisFrame;

    // Whether the box's drawing was already warmed when the frame being drawn began, and whether it was
    // before the first press. The drawer, its atlas pages, its buffers and the first write of its draw list
    // are the scene's own rather than the surface's pieces, so they are counted here: a press frame that did
    // them is the same hitch, and a run says so by what the frame did and not by what it took
    // (MomentsOverAHost.TheBoxsDrawingIsWarmed).
    private bool _theBoxsDrawingWasWarmedBeforeThisFrame;
    private bool _theBoxsDrawingWasWarmedBeforeTheFirstPress;

    // The frames of the whole pass that made a piece of it, the scene's setup frames included, and the
    // longest of them: the preparation falls in the frames before the first measured one, which a bench row
    // does not time, so the scene times them itself rather than leaving the trade unmeasured.
    private int _framesThatPrepared;
    private TimeSpan _theLongestPreparingFrame;

    // What had been made before the first press was read, which is the preparation itself: a zero here with a
    // zero in the press frame would mean nothing was ever made, not that the press was prepared for.
    private long _oneTimePiecesBeforeTheFirstPress = -1;

    // Zones the frame thread had closed when the last frame ended: a frame's zones are the ones it closed
    // while it drew, and the profiler counts from the start of the pass (Profiler.ZonesClosedOn).
    private long _zonesClosedBeforeThisFrame;

    // Whether this scene was the one that switched recording on, which is the only case it switches it off
    // again: a run asked for a hitch capture records every frame and keeps its zones for its own report.
    private bool _theZonesWereSwitchedOnForThePress;

    /// <summary>What the parts of one report's press took, in nanoseconds, in the order they were taken.</summary>
    internal ReadOnlySpan<long> ThePressTookNanoseconds(int report) =>
        _thePressTook.AsSpan(report * TheZonesOfAPress.Length, TheZonesOfAPress.Length);

    /// <summary>The frame one report's press was read in, or zero before that press.</summary>
    internal long ThePressFrame(int report) => _thePressFrame[report];

    /// <summary>The one-time pieces one report's press frame had to make, which must be none.</summary>
    internal long ThePressMadeForTheFirstTime(int report) => _thePressMadeForTheFirstTime[report];

    /// <summary>
    /// The one-time pieces made before the first press was read - the preparation the frames before it did -
    /// or none where no press has been read yet.
    /// </summary>
    internal long OneTimePiecesBeforeTheFirstPress => long.Max(_oneTimePiecesBeforeTheFirstPress, 0);

    /// <summary>What the report surface has made for the first time over the whole pass.</summary>
    internal long OneTimePiecesMade => _moments.OneTimePiecesMade;

    /// <summary>The frames of the pass that made a piece of that work, the scene's setup frames included.</summary>
    internal int FramesThatPrepared => _framesThatPrepared;

    /// <summary>The longest of those frames, which is what preparing ahead cost where it landed.</summary>
    internal TimeSpan TheLongestPreparingFrame => _theLongestPreparingFrame;

    // Every frame this scene draws, setup frames and measured frames alike, so a frame that made a piece of
    // the one-time work a press needs is timed and counted wherever it falls.
    private FrameReport DrawTheHostsFrame()
    {
        _oneTimePiecesBeforeThisFrame = _moments.OneTimePiecesMade;
        _theBoxsDrawingWasWarmedBeforeThisFrame = _moments.TheBoxsDrawingIsWarmed;
        var at = Stopwatch.GetTimestamp();
        var report = _host.NextFrame(Background);
        if (WhatThisFrameMade() > 0)
        {
            _framesThatPrepared++;
            _theLongestPreparingFrame = TimeSpan.FromTicks(
                long.Max(_theLongestPreparingFrame.Ticks, Stopwatch.GetElapsedTime(at).Ticks));
        }

        return report;
    }

    // What the frame just drawn made for the first time, which is none of them once the preparation is done.
    private int WhatThisFrameMade() => _moments.OneTimePiecesMade - _oneTimePiecesBeforeThisFrame;

    // What a part is called in a count and in the JSON.
    private static string ThePartNamed(string zone) =>
        zone[(zone.IndexOf(TheEndOfTheSurfacesName, StringComparison.Ordinal) + 1)..];

    // Switched on for the frame the press is read in and off again once its parts have been taken, whatever
    // the run itself asked for: a zone opened while the profiler records nothing reads no clock, so the
    // frames of the warmed idle path pay nothing for what a press reports (design section 9).
    private void RecordWhatThePressSpendsItsFrameOn()
    {
        if (_host.Profiler is { Capturing: false } zones)
        {
            zones.Capturing = true;
            _theZonesWereSwitchedOnForThePress = true;
        }
    }

    // The parts of the press, read off the frame's own records as soon as it has been drawn: a press is one
    // frame, and the zones of that frame are the ones it closed while it drew. Taken on the frame the press
    // was read in - the frame the flow is waiting to let the key go after - so the box being laid out again
    // on every frame it stands reaches no report's parts.
    private void TakeThePartsOfThePressFrame()
    {
        if (_host.Profiler is not { } zones)
        {
            return;
        }

        var closed = zones.ZonesClosedOn(0);
        var ofThisFrame = (int)long.Min(closed - _zonesClosedBeforeThisFrame, zones.RecordCountOn(0));
        _zonesClosedBeforeThisFrame = closed;
        if (_step != StepOfTheFlow.LetTheKeyGo)
        {
            return;
        }

        var held = zones.RecordCountOn(0);
        var frequency = zones.TimestampFrequency;
        var into = _reportBeingCollected * TheZonesOfAPress.Length;
        for (var zone = 0; zone < ofThisFrame; zone++)
        {
            var record = zones.GetRecordOn(0, held - ofThisFrame + zone);
            var part = Array.IndexOf(TheZonesOfAPress, record.Name);
            if (part >= 0)
            {
                _thePressTook[into + part] += ScenarioMeasurement.Nanoseconds(record.Duration, frequency);
            }
        }

        _thePressFrame[_reportBeingCollected] = _frame;
        _thePressMadeForTheFirstTime[_reportBeingCollected] = WhatThisFrameMade();
        if (_oneTimePiecesBeforeTheFirstPress < 0)
        {
            _oneTimePiecesBeforeTheFirstPress = _oneTimePiecesBeforeThisFrame;
            _theBoxsDrawingWasWarmedBeforeTheFirstPress = _theBoxsDrawingWasWarmedBeforeThisFrame;
        }
        if (_theZonesWereSwitchedOnForThePress)
        {
            zones.Capturing = false;
            _theZonesWereSwitchedOnForThePress = false;
        }
    }
}
