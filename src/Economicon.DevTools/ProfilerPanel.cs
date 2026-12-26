// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Render;

namespace Economicon.DevTools;

/// <summary>
/// What the tools' profiler shows of a running game: the world's systems grouped by the module that brought
/// them, each with what its latest, middle and worst tick cost, and the passes of the frame being drawn with
/// what each of them cost the frame thread. The systems are a <c>systems</c> state query answered at a tick
/// boundary (<see cref="StateQueries"/>), so the panel shows exactly what <c>econ inspect systems</c> and the
/// control API answer; the passes are read off the host's own frame report, which carries them on every frame
/// with no capture switched on (<see cref="Economicon.Host.HostFrameReport.Passes"/>).
/// </summary>
/// <remarks>
/// The systems listing is built when an answer arrives, which is when a developer clicked, and never on a
/// frame of its own. The frame's passes move every frame, so they are kept as characters in a buffer of this
/// panel's own and never as a string, exactly as the console's transcript is: the frame writes those
/// characters straight into the widget and allocates nothing (work/m5-devtools-console/progress.md, T7).
/// </remarks>
internal sealed class ProfilerPanel
{
    /// <summary>What the profiler says before the run has been asked for its systems.</summary>
    internal const string NothingAskedYet = "Nothing asked yet.";

    /// <summary>
    /// What the profiler says between a playback being replayed to another tick and the run answering its
    /// systems again: the systems it showed were of the world as the playback left it, timed over its ticks.
    /// </summary>
    internal const string ThePlaybackMoved = "The playback moved; asking the systems of the world it now holds.";

    /// <summary>What it says where the run is not watching for hitches, a shipped build among them.</summary>
    internal const string NoCaptureArmed = "No hitch capture armed.";

    /// <summary>What it says where a capture is armed and no frame has gone over the budget yet.</summary>
    internal const string NothingOverTheBudgetYet = "No frame over the budget yet.";

    // The one query the profiler asks. Written here rather than built, so a click costs no string.
    private const string TheSystems = "systems";

    // What the systems listing says while it holds none, as the inspector's own listings say it.
    private const string NothingShown = "Nothing shown yet.";

    // What one line of the frame's passes holds at the widest: the pass's name, a space, and the time, which
    // is a frame of milliseconds and so never long. One line a pass, each ended by a newline.
    private const int CharactersAPassLine = 32;

    // How many passes a frame runs, which is every value RenderPass declares: the buffer above holds a line
    // for each of them.
    private const int PassesAFrameRuns = (int)RenderPass.Ui + 1;

    private readonly StateQueries _queries;
    private readonly Host.HostFrameReport _frames;
    private readonly StringBuilder _lines = new();
    private readonly char[] _passes = new char[PassesAFrameRuns * CharactersAPassLine];

    private int _passesLength;
    private int _from;
    private int? _wantedFrom;
    private bool _answered;
    private int _hitchesShown = -1;
    private int _overTheBudgetShown = -1;

    internal ProfilerPanel(StateQueries queries, Host.HostFrameReport frames)
    {
        _queries = queries;
        _frames = frames;
    }

    /// <summary>Which tick boundary the systems on show came from, or that the run has not answered yet.</summary>
    internal string Showing { get; private set; } = NothingAskedYet;

    /// <summary>
    /// Which part of the systems listing is shown: where the page starts, how many systems the world runs and
    /// where the next page starts. Also where a refusal is said, because a refusal answers the asking.
    /// </summary>
    internal string Page { get; private set; } = NothingAskedYet;

    /// <summary>
    /// The world's systems, grouped under the module that brought each, with the latest, middle and worst
    /// tick of every one of them in microseconds.
    /// </summary>
    internal string Systems { get; private set; } = NothingShown;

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

    /// <summary>Where the next page of the systems on show starts, or null where it reached the end.</summary>
    internal int? Next { get; private set; }

    /// <summary>Whether the profiler asked the run for the systems and the run has not answered yet.</summary>
    internal bool Waiting { get; private set; }

    /// <summary>Whether a click is waiting for the one state channel to be free before it is asked.</summary>
    internal bool WantsAnAnswer => _wantedFrom is not null;

    /// <summary>Whether what the profiler shows moved since the tools last wrote it into their widgets.</summary>
    internal bool Moved { get; private set; }

    /// <summary>Takes what moved, so the next frame writes nothing until something moves again.</summary>
    internal void TakeWhatMoved() => Moved = false;

    /// <summary>Asks the run for its systems from the first page.</summary>
    internal void Ask() => _wantedFrom = 0;

    /// <summary>
    /// Asks the run for the page of systems on show again, for a world a playback has replayed to another
    /// tick (<see cref="ReplayScrubber"/>): what it shows is the systems of the world as the playback left
    /// it, timed over the ticks it played there. A profiler the run has answered nothing to has nothing to
    /// ask again. The frame's own passes and the hitches stand: those are of the host's frames and not of
    /// its world.
    /// </summary>
    internal void AskTheWorldItNowHoldsAgain()
    {
        if (!_answered)
        {
            return;
        }

        Systems = NothingShown;
        Showing = ThePlaybackMoved;
        Next = null;
        Moved = true;
        _wantedFrom = _from;
    }

    /// <summary>
    /// Asks for the next page of systems. A page that reached the end is asked again rather than walked
    /// past, as the inspector's is, so clicking on at the end shows the same last page.
    /// </summary>
    internal void PageForward() => _wantedFrom = Next ?? _from;

    /// <summary>Asks for the page before the one on show, stopping at the first.</summary>
    internal void PageBack() => _wantedFrom = int.Max(_from - StateQueries.RowsAPage, 0);

    /// <summary>
    /// Asks the run for what the last click wanted, where the one channel is free to carry it. A frame whose
    /// channel still holds another tool's query leaves the click where it is and asks it on a later frame,
    /// so a click is never lost to a plot being answered.
    /// </summary>
    internal void AskWhatWasClicked()
    {
        if (_queries.Waiting)
        {
            return;
        }

        var from = _wantedFrom!.Value;
        _wantedFrom = null;
        if (!_queries.Ask(TheSystems, from) && _queries.Refusal is { } refused)
        {
            Page = refused;
            Moved = true;
            return;
        }

        _from = from;
        Waiting = true;
    }

    /// <summary>
    /// Takes whatever the run has answered the profiler, and answers whether what it shows moved. A frame
    /// with nothing of the profiler's outstanding reads nothing.
    /// </summary>
    internal bool ReadWhatTheRunAnswered()
    {
        if (!Waiting)
        {
            return false;
        }

        if (!_queries.ReadWhatTheRunAnswered())
        {
            // A refusal with the query still outstanding is not of this ask: somebody else's was refused,
            // and giving the profiler's query up here would leave the channel carrying an answer no tool is
            // waiting for, as the plots' reading guards against too (MetricPlots.ReadWhatTheRunAnswered).
            if (_queries.Refusal is not { } refused || _queries.Waiting)
            {
                return false;
            }

            Waiting = false;
            Page = refused;
            Moved = true;
            return true;
        }

        Waiting = false;
        _answered = true;
        using var answer = JsonDocument.Parse(_queries.Answer);
        Read(answer.RootElement);
        Moved = true;
        return true;
    }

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

    private void Read(JsonElement answer)
    {
        Next = answer.TryGetProperty("next", out var next) && next.ValueKind == JsonValueKind.Number
            ? next.GetInt32()
            : null;
        Showing = string.Create(
            CultureInfo.InvariantCulture,
            $"Systems of the world at tick {_queries.AnsweredAt}, timed over {Whole(answer, "ticksTimed")} ticks");
        var total = Whole(answer, "total");
        var from = Whole(answer, "from");
        Page = string.Create(
            CultureInfo.InvariantCulture,
            $"{from} to {from + Listed(answer) - 1} of {total}, next {(Next is { } at ? at.ToString(CultureInfo.InvariantCulture) : "none")}");
        Systems = TheModulesAndTheirSystems(answer);
    }

    // A module's ID on a line of its own with its systems under it, each with the three times the answer
    // carries, so which module spent the tick is read off the shape of the listing.
    private string TheModulesAndTheirSystems(JsonElement answer)
    {
        _lines.Clear();
        if (!answer.TryGetProperty("modules", out var modules))
        {
            return Systems;
        }

        for (var at = 0; at < modules.GetArrayLength(); at++)
        {
            var module = modules[at];
            _lines.Append(module.GetProperty("module").GetString()).Append('\n');
            var systems = module.GetProperty("systems");
            for (var system = 0; system < systems.GetArrayLength(); system++)
            {
                WriteTheSystem(systems[system]);
            }
        }

        if (_lines.Length > 0 && _lines[^1] == '\n')
        {
            _lines.Length--;
        }

        return _lines.ToString();
    }

    private void WriteTheSystem(JsonElement system) => _lines
        .Append("  ")
        .Append(system.GetProperty("system").GetString())
        .Append(' ')
        .Append(system.GetProperty("phase").GetString())
        .Append(CultureInfo.InvariantCulture, $" {Microseconds(system, "latestNanoseconds"):F1}")
        .Append(CultureInfo.InvariantCulture, $" {Microseconds(system, "medianNanoseconds"):F1}")
        .Append(CultureInfo.InvariantCulture, $" {Microseconds(system, "worstNanoseconds"):F1}")
        .Append('\n');

    // A system's time in the microseconds a developer reads a tick in: a tick of a hundred systems is
    // milliseconds, so a system is tenths of a microsecond at its smallest and nanoseconds read as noise.
    private static double Microseconds(JsonElement system, string name) =>
        system.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt64() / 1000.0
            : 0;

    // How many systems the page holds, over all the modules it names: what the page line counts to.
    private static int Listed(JsonElement answer)
    {
        if (!answer.TryGetProperty("modules", out var modules))
        {
            return 0;
        }

        var listed = 0;
        for (var at = 0; at < modules.GetArrayLength(); at++)
        {
            listed += modules[at].GetProperty("systems").GetArrayLength();
        }

        return listed;
    }

    private static int Whole(JsonElement answer, string name) =>
        answer.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : 0;
}
