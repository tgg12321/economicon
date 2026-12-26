// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Render;

namespace Economicon.DevTools;

/// <summary>
/// What the profiler shows of the host's own frames rather than of its world: the passes of the frame being
/// drawn with what each cost the frame thread, and the frames a hitch capture caught going over the budget
/// with the zones each of them was in. Both are read off the host's own frame report
/// (<see cref="Economicon.Host.HostFrameReport"/>) and neither is a state query, so neither moves when the
/// playback the tools are open over is replayed to another tick.
/// </summary>
/// <remarks>
/// The frame's passes move every frame, so they are kept as characters in a buffer of the panel's own and
/// never as a string, exactly as the console's transcript is: the frame writes those characters straight into
/// the widget and allocates nothing (work/m5-devtools-console/progress.md, T7). In a file of its own, as the
/// inspector's reading of an answer is: what a frame cost and what a world holds are two things to read.
/// </remarks>
internal sealed partial class ProfilerPanel
{
    /// <summary>What it says where the run is not watching for hitches, a shipped build among them.</summary>
    internal const string NoCaptureArmed = "No hitch capture armed.";

    /// <summary>What it says where a capture is armed and no frame has gone over the budget yet.</summary>
    internal const string NothingOverTheBudgetYet = "No frame over the budget yet.";

    // What one line of the frame's passes holds at the widest: the pass's name, a space, and the time, which
    // is a frame of milliseconds and so never long. One line a pass, each ended by a newline.
    private const int CharactersAPassLine = 32;

    // How many passes a frame runs, which is every value RenderPass declares: the buffer below holds a line
    // for each of them.
    private const int PassesAFrameRuns = (int)RenderPass.Ui + 1;

    private readonly char[] _passes = new char[PassesAFrameRuns * CharactersAPassLine];

    private int _passesLength;
    private int _hitchesShown = -1;
    private int _overTheBudgetShown = -1;

    /// <summary>
    /// The passes of the frame last submitted, one to a line with what recording it cost, as characters: what
    /// the tools' own widget is told to say every frame.
    /// </summary>
    internal ReadOnlySpan<char> FramePasses => _passes.AsSpan(0, _passesLength);

    /// <summary>
    /// How many frames of the run went over the hitch budget and how many of them the capture kept, or that
    /// nothing is watching for them.
    /// </summary>
    internal string HitchState { get; private set; } = NoCaptureArmed;

    /// <summary>
    /// The frames that went over the budget, one line each with the zones that frame was in under it, or
    /// that nothing is watching for them.
    /// </summary>
    internal string Hitches { get; private set; } = NoCaptureArmed;

    /// <summary>
    /// Writes the passes of the frame the host last submitted into this panel's own buffer. Called between
    /// frames, on the thread that owns the host; allocates nothing, on this frame or any other.
    /// </summary>
    internal void ReadTheFramesPasses()
    {
        var written = 0;
        foreach (var pass in _frames.Passes)
        {
            var line = _passes.AsSpan(written, CharactersAPassLine);
            var name = NameOf(pass.Pass);
            name.CopyTo(line);
            line[name.Length] = ' ';

            // Milliseconds with three places, as the rest of the engine's reports say a frame's times, and
            // written into the buffer rather than formatted into a string: a frame writes this one and
            // allocates nothing.
            if (!pass.CpuTimeToRecord.TotalMilliseconds.TryFormat(
                line[(name.Length + 1)..], out var figures, "F3", CultureInfo.InvariantCulture))
            {
                figures = 0;
            }

            written += name.Length + 1 + figures;
            if (pass.Pass != RenderPass.Ui)
            {
                _passes[written++] = '\n';
            }
        }

        _passesLength = written;
    }

    /// <summary>
    /// Takes whatever hitches the run has captured since this was last called, and answers whether what the
    /// panel shows moved. A frame where none was captured compares two counts and does nothing else: it
    /// builds no string and allocates nothing (work/m5-inspector-profiler/goal.md, T8).
    /// </summary>
    internal bool ReadWhatWentOverTheBudget()
    {
        if (_frames.Hitches is not { } hitches)
        {
            return false;
        }

        if (hitches.Total == _overTheBudgetShown && hitches.Captured == _hitchesShown)
        {
            return false;
        }

        // The total counts on past the hitches kept in full, so the state line is rewritten by itself: a run
        // past the capture's limit goes on saying how many frames went over even though the listing stands.
        _overTheBudgetShown = hitches.Total;
        this.HitchState = string.Create(
            CultureInfo.InvariantCulture,
            $"{hitches.Total} over {hitches.Budget.TotalMilliseconds:F1} ms, {hitches.Captured} kept");
        if (hitches.Captured != _hitchesShown)
        {
            _hitchesShown = hitches.Captured;
            this.Hitches = TheHitchesAndTheirZones(hitches);
        }

        this.Moved = true;
        return true;
    }

    // A frame's own line with the zones it was in indented under it, so which stage of a slow frame took the
    // time is read off the shape of the listing, as the systems' grouping is.
    private string TheHitchesAndTheirZones(Host.CapturedHitches hitches)
    {
        _lines.Clear();
        for (var at = 0; at < hitches.Captured; at++)
        {
            var hitch = hitches.GetHitch(at);
            _lines.Append(CultureInfo.InvariantCulture, $"frame {hitch.Frame} {hitch.Duration.TotalMilliseconds:F3} ms");
            // The frame's own work is what it was judged on; what it blocked on the GPU for is said beside
            // it, because the views zone below still holds that wait (Economicon.Host.Hitch).
            if (hitch.WaitedForAFrameInFlight > TimeSpan.Zero)
            {
                _lines.Append(
                    CultureInfo.InvariantCulture,
                    $" (+{hitch.WaitedForAFrameInFlight.TotalMilliseconds:F3} ms waiting for the GPU)");
            }

            if (hitch.ZonesOmitted > 0)
            {
                _lines.Append(CultureInfo.InvariantCulture, $" (+{hitch.ZonesOmitted} zones lost)");
            }

            _lines.Append('\n');
            for (var zone = 0; zone < hitch.ZoneCount; zone++)
            {
                WriteTheZone(hitches.GetZone(at, zone));
            }
        }

        if (_lines.Length > 0 && _lines[^1] == '\n')
        {
            _lines.Length--;
        }

        return _lines.Length == 0 ? NothingOverTheBudgetYet : _lines.ToString();
    }

    // A zone in the microseconds a frame is read in: where in its frame it fell and what it took.
    private void WriteTheZone(Host.HitchZone zone) => _lines
        .Append("  ")
        .Append(zone.Name)
        .Append(CultureInfo.InvariantCulture, $" {zone.StartNanoseconds / 1000.0:F1}")
        .Append(CultureInfo.InvariantCulture, $" {zone.DurationNanoseconds / 1000.0:F1}")
        .Append('\n');

    // The name the engine's own frame report writes a pass under (FrameReport), so the panel and the JSON an
    // agent reads call the same pass the same thing.
    private static string NameOf(RenderPass pass) => pass switch
    {
        RenderPass.Shadows => "shadows",
        RenderPass.Scene => "scene",
        RenderPass.Overlays => "overlays",
        _ => "ui",
    };
}
