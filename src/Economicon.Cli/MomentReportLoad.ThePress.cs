// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <content>
/// What one press of the report key spent its frame on, part by part: the views read and the picture
/// selected, the capture begun, the box built, the box laid out and the copy of the world queued. The press
/// is the only frame of a report that does any work at all, so what a hitch of the flow is made of is read
/// here and reported beside the frame times (work/moment-report-frame/goal.md, <c>Done when</c>).
/// </content>
internal sealed partial class MomentReportLoad
{
    // The zones the report surface opens for the parts of a press (Economicon.Moments.ReportZones), named
    // here as the text a record carries: a part the press path renamed reports nothing, which its own test
    // shows, and this scene goes on reporting the parts it knows.
    private static readonly string[] TheZonesOfAPress =
        ["report:picture", "report:capture", "report:box", "report:layout", "report:copy"];

    // What the zones are called where a count or the JSON names a part: "report:" says which surface opened
    // the zone, which a reader of this row already knows.
    private const string TheZonePrefix = "report:";

    // What each part of each report's press took, in nanoseconds: one row of parts a report.
    private readonly long[] _thePressTook = new long[Reports * TheZonesOfAPress.Length];

    // The frame each press was read in, which is the frame its parts were taken from.
    private readonly long[] _thePressFrame = new long[Reports];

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

    // What a part is called in a count and in the JSON.
    private static string ThePartNamed(string zone) => zone[TheZonePrefix.Length..];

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
        if (_theZonesWereSwitchedOnForThePress)
        {
            zones.Capturing = false;
            _theZonesWereSwitchedOnForThePress = false;
        }
    }
}
