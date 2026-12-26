// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// What the tools' screen shows and what a click on one of its buttons gives. The three time commands and the
/// five speeds go straight to the host's own controls (<see cref="TimeControls"/>); the console line and the
/// tunable change go to the two calls the game's program handed in. Nothing here builds a widget: the screen
/// is the layout files of <c>economicon.devtools</c> and this is only what they read.
/// </summary>
/// <remarks>
/// The console's transcript is the one value here that moves every frame while an agent drives the tools, so
/// it is kept as characters in buffers of this view's own and never as a string: a frame that ran a line
/// writes those characters straight into the transcript's widget (<see cref="TextWidget.Say"/>) and allocates
/// nothing. The other three values move at the speed a person clicks, so each is a bound text property and a
/// click that moves one costs the one string it is shown as (work/m5-devtools-console/progress.md, T7).
/// </remarks>
[ViewModel]
internal sealed partial class ToolsView
{
    /// <summary>How many of the console's most recent lines the transcript shows.</summary>
    internal const int LinesOfTheTranscript = 24;

    // What the time strip says between a control being queued and the run answering it. Literals, so a click
    // that only asks costs no string and the one string a control costs is the boundary it answered with.
    private const string WaitingToHold = "Waiting for the run to hold at a tick boundary.";
    private const string WaitingToGoOn = "Waiting for the run to go on.";
    private const string WaitingToStep = "Waiting for the run to finish the step.";
    private const string WaitingToTakeTheSpeed = "Waiting for the run to take the speed.";

    private readonly TimeControls _time;
    private readonly ConsoleRun _run;
    private readonly TunableChange _change;

    // The transcript's lines as a ring of character slots, oldest leaving when the newest arrives, and the
    // whole transcript joined into one buffer for the widget to say. Both are taken once, at setup.
    private readonly char[] _lines = new char[LinesOfTheTranscript * ToolsScreen.MostCharactersALineHolds];
    private readonly int[] _lengths = new int[LinesOfTheTranscript];
    private readonly char[] _transcript =
        new char[LinesOfTheTranscript * (ToolsScreen.MostCharactersALineHolds + 1)];

    // What a line being shown is written into before it goes to a slot: the typed line with its mark, and
    // whatever the game's own call answers it with.
    private readonly char[] _shown = new char[ToolsScreen.MostCharactersALineHolds];
    private readonly char[] _answered = new char[ToolsScreen.MostCharactersALineHolds];

    // What is standing in the tools' three entry fields, read off them before a command is given: a command
    // takes no argument, so what was typed reaches this view that way.
    private readonly char[] _entry = new char[ToolsScreen.MostCharactersALineHolds];
    private readonly char[] _tunable = new char[ToolsScreen.MostCharactersALineHolds];
    private readonly char[] _value = new char[ToolsScreen.MostCharactersALineHolds];

    private int _entryLength;
    private int _tunableLength;
    private int _valueLength;
    private int _lineCount;
    private int _next;
    private int _transcriptLength;

    internal ToolsView(
        TimeControls time,
        ConsoleRun run,
        TunableChange change,
        StateQueries state,
        ReplayScrubbing? scrubbing)
    {
        _time = time;
        _run = run;
        _change = change;
        _inspector = new Inspector(state);
        _plots = new MetricPlots(state);
        _profiler = new ProfilerPanel(state, state.Frames);
        _scrubber = new ReplayScrubber(scrubbing);
        ShowTheTime(0);
        ShowTheInspectorBeforeAnythingIsAsked();
        ShowThePlotsBeforeAnyIsAdded();
        ShowTheProfilerBeforeAnythingIsAsked();
        ShowTheScrubberBeforeARecordingIsOpened();
    }

    /// <summary>Where the run stands: the tick it is at, whether it is held, and the speed it goes on at.</summary>
    [Bound("state")]
    public partial string State { get; set; }

    /// <summary>
    /// What a reload of the packs was refused for, with its pack, file and line, or nothing at all while
    /// nothing is wrong. A bound value, so a pack shows it wherever and however it likes.
    /// </summary>
    [Bound("fault")]
    public partial string Fault { get; set; }

    /// <summary>
    /// Why the world is still running on the content it had, where a reload of the packs' defs never came
    /// into use: the engine's own words, with no file and no line, because content the engine refuses a
    /// reload for loaded cleanly. Nothing at all while the world is on what was last saved.
    /// </summary>
    [Bound("kept")]
    public partial string Kept { get; set; }

    /// <summary>Every tunable of the world with its type, range and value, one to a line.</summary>
    [Bound("tunables")]
    public partial string Tunables { get; set; }

    /// <summary>What the last tunable change was answered with, which is the reason a refusal was refused for.</summary>
    [Bound("answer")]
    public partial string Answer { get; set; }

    /// <summary>
    /// The console's most recent lines, each on a line of its own, as characters: what the transcript's own
    /// widget is told to say every frame.
    /// </summary>
    internal ReadOnlySpan<char> Transcript => _transcript.AsSpan(0, _transcriptLength);

    /// <summary>Asks the run to hold at the tick it has finished.</summary>
    [Bound("pause")]
    public void Hold() => AskedTheRun(_time.Pause(), WaitingToHold);

    /// <summary>Asks the run to go on at the speed it is set to.</summary>
    [Bound("resume")]
    public void GoOn() => AskedTheRun(_time.Resume(), WaitingToGoOn);

    /// <summary>
    /// Asks a held run for exactly one more tick. A run that is going on is not stepped: stepping counts from
    /// a boundary, so the panel says to hold it first rather than holding it unasked.
    /// </summary>
    [Bound("step")]
    public void Step()
    {
        if (!_time.Paused)
        {
            State = "Hold the run before stepping it one tick.";
            return;
        }

        AskedTheRun(_time.StepOneTick(), WaitingToStep);
    }

    /// <summary>Goes on at the slowest of the five speeds.</summary>
    [Bound("speed-1")]
    public void Slowest() => GoOnAt(1);

    /// <summary>Goes on at the second of the five speeds.</summary>
    [Bound("speed-2")]
    public void Slow() => GoOnAt(2);

    /// <summary>Goes on at the host's own rate, which is the middle of the five.</summary>
    [Bound("speed-3")]
    public void Normal() => GoOnAt(TimeControls.NormalSpeed);

    /// <summary>Goes on at the fourth of the five speeds.</summary>
    [Bound("speed-4")]
    public void Fast() => GoOnAt(4);

    /// <summary>Goes on at the fastest of the five speeds.</summary>
    [Bound("speed-5")]
    public void Fastest() => GoOnAt(TimeControls.FastestSpeed);

    /// <summary>
    /// Runs what is standing in the console's entry and shows the line and what it was answered with. An
    /// empty entry runs nothing and leaves the transcript as it was.
    /// </summary>
    [Bound("run")]
    public void Run()
    {
        if (_entryLength == 0)
        {
            return;
        }

        Show(TheLineAsItWasTyped());
        Show(_answered.AsSpan(0, Written(_run(_entry.AsSpan(0, _entryLength), _answered))));
    }

    /// <summary>
    /// Submits the value standing beside the tunable named in the panel, and shows what the change was
    /// answered with. A panel with no tunable named submits nothing.
    /// </summary>
    [Bound("set")]
    public void Set()
    {
        // A set is a command, so a program whose host plays a recording back takes none of them: the panel
        // says so rather than handing the game a change its own playback would refuse frames later
        // (work/m5-replay-scrubber/plan.json, T6).
        if (_scrubber.WhyTheWorldTakesNoCommand is { } why)
        {
            Answer = why;
            return;
        }

        if (_tunableLength == 0)
        {
            Answer = "Name the tunable to change.";
            return;
        }

        var written = Written(
            _change(_tunable.AsSpan(0, _tunableLength), _value.AsSpan(0, _valueLength), _answered));

        // One string per click, which is as often as a person clicks: the panel's answer is a bound value, so
        // a pack may show it wherever it likes.
        Answer = new string(_answered.AsSpan(0, written));
    }

    /// <summary>What is standing in the console's entry, copied off that field before a command is given.</summary>
    internal void TypedIntoTheConsole(ReadOnlySpan<char> line) => _entryLength = Copied(line, _entry);

    /// <summary>What is standing in the panel's tunable field.</summary>
    internal void TypedAsTheTunable(ReadOnlySpan<char> name) => _tunableLength = Copied(name, _tunable);

    /// <summary>What is standing in the panel's value field.</summary>
    internal void TypedAsTheValue(ReadOnlySpan<char> value) => _valueLength = Copied(value, _value);

    /// <summary>
    /// Shows one more line in the console's transcript, the oldest line leaving when the newest arrives. A
    /// line longer than a line holds is cut to it, as the console's own lines are.
    /// </summary>
    internal void Show(ReadOnlySpan<char> line)
    {
        var slot = _next * ToolsScreen.MostCharactersALineHolds;
        _lengths[_next] = Copied(line, _lines.AsSpan(slot, ToolsScreen.MostCharactersALineHolds));
        _next = (_next + 1) % LinesOfTheTranscript;
        _lineCount = int.Min(_lineCount + 1, LinesOfTheTranscript);
        JoinTheLines();
    }

    // As many characters as fit, and how many that was: every buffer here is one line long, so a line past
    // that is cut rather than refused.
    private static int Copied(ReadOnlySpan<char> from, Span<char> into)
    {
        var length = int.Min(from.Length, into.Length);
        from[..length].CopyTo(into);
        return length;
    }

    // What a call that wrote into a one-line buffer says it wrote, held to that buffer: a game's own call
    // answering more than it was given room for would otherwise read past what it wrote.
    private static int Written(int characters) =>
        int.Clamp(characters, 0, ToolsScreen.MostCharactersALineHolds);

    // The typed line with the mark that says it was typed, which is what the transcript shows above its answer.
    private ReadOnlySpan<char> TheLineAsItWasTyped()
    {
        "> ".CopyTo(_shown);
        var length = 2 + Copied(_entry.AsSpan(0, _entryLength), _shown.AsSpan(2));
        return _shown.AsSpan(0, length);
    }

    // The lines the ring holds, oldest first, written into the one buffer the transcript's widget says.
    private void JoinTheLines()
    {
        var written = 0;
        var oldest = (_next - _lineCount + LinesOfTheTranscript) % LinesOfTheTranscript;
        for (var shown = 0; shown < _lineCount; shown++)
        {
            if (shown > 0)
            {
                _transcript[written++] = '\n';
            }

            var slot = (oldest + shown) % LinesOfTheTranscript;
            _lines
                .AsSpan(slot * ToolsScreen.MostCharactersALineHolds, _lengths[slot])
                .CopyTo(_transcript.AsSpan(written));
            written += _lengths[slot];
        }

        _transcriptLength = written;
    }

    /// <summary>
    /// Takes whatever the run has answered the control the strip is waiting on, and shows the boundary it
    /// reached. A frame with nothing outstanding reads nothing and writes nothing.
    /// </summary>
    internal void ReadWhatTheRunAnswered()
    {
        if (_time.ReadWhatTheRunAnswered())
        {
            ShowTheTime(_time.AnsweredAt);
        }
    }

    // What the strip says once a control has been given: the run was asked and the strip waits for it, or it
    // still owes an answer to the control before and the strip is already saying so.
    private void AskedTheRun(bool asked, string waiting)
    {
        if (asked)
        {
            State = waiting;
        }
    }

    // A speed is the tools' own and takes effect at once on a held run, which is asked nothing for it, so
    // that one shows the boundary the run is still held at rather than waiting for an answer.
    private void GoOnAt(int speed)
    {
        if (_time.ChangeSpeedTo(speed))
        {
            State = WaitingToTakeTheSpeed;
        }
        else if (!_time.Waiting)
        {
            ShowTheTime(_time.AnsweredAt);
        }
    }

    private void ShowTheTime(long tick)
    {
        var how = _time.Paused ? "held" : "running";
        State = string.Create(
            CultureInfo.InvariantCulture,
            $"Tick {tick}, {how} at speed {_time.Speed} ({_time.TicksPerSecond} ticks a second)");
    }
}
