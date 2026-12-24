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
[ViewModel]
internal sealed partial class ToolsView
{
    /// <summary>How many of the console's most recent lines the transcript shows.</summary>
    internal const int LinesOfTheTranscript = 24;

    private readonly TimeControls _time;
    private readonly ConsoleRun _run;
    private readonly TunableChange _change;

    // The transcript's lines, oldest first, so the oldest leaves when the newest arrives.
    private readonly Queue<string> _lines = new(LinesOfTheTranscript + 1);

    internal ToolsView(TimeControls time, ConsoleRun run, TunableChange change)
    {
        _time = time;
        _run = run;
        _change = change;
        ShowTheTime(0);
    }

    /// <summary>Where the run stands: the tick it is at, whether it is held, and the speed it goes on at.</summary>
    [Bound("state")]
    public partial string State { get; set; }

    /// <summary>The console's most recent lines, each on a line of its own.</summary>
    [Bound("transcript")]
    public partial string Transcript { get; set; }

    /// <summary>Every tunable of the world with its type, range and value, one to a line.</summary>
    [Bound("tunables")]
    public partial string Tunables { get; set; }

    /// <summary>What the last tunable change was answered with, which is the reason a refusal was refused for.</summary>
    [Bound("answer")]
    public partial string Answer { get; set; }

    /// <summary>
    /// The line typed into the console's entry, which the tools' screen reads off that field before it gives
    /// a command: a command takes no argument, so what was typed reaches the view model this way.
    /// </summary>
    internal string Entry { get; set; } = string.Empty;

    /// <summary>The tunable named in the panel's own field, read off it the same way.</summary>
    internal string Tunable { get; set; } = string.Empty;

    /// <summary>The value typed beside that name, read off it the same way.</summary>
    internal string Value { get; set; } = string.Empty;

    /// <summary>Holds the run at the tick it has finished.</summary>
    [Bound("pause")]
    public void Hold() => ShowTheTime(_time.Pause());

    /// <summary>Lets the run go on at the speed it is set to.</summary>
    [Bound("resume")]
    public void GoOn() => ShowTheTime(_time.Resume());

    /// <summary>
    /// Runs exactly one tick of a held run. A run that is going on is not stepped: stepping counts from a
    /// boundary, so the panel says to hold it first rather than holding it unasked.
    /// </summary>
    [Bound("step")]
    public void Step()
    {
        if (!_time.Paused)
        {
            State = "Hold the run before stepping it one tick.";
            return;
        }

        ShowTheTime(_time.StepOneTick());
    }

    /// <summary>Goes on at the slowest of the five speeds.</summary>
    [Bound("speed-1")]
    public void Slowest() => ShowTheTime(_time.ChangeSpeedTo(1));

    /// <summary>Goes on at the second of the five speeds.</summary>
    [Bound("speed-2")]
    public void Slow() => ShowTheTime(_time.ChangeSpeedTo(2));

    /// <summary>Goes on at the host's own rate, which is the middle of the five.</summary>
    [Bound("speed-3")]
    public void Normal() => ShowTheTime(_time.ChangeSpeedTo(TimeControls.NormalSpeed));

    /// <summary>Goes on at the fourth of the five speeds.</summary>
    [Bound("speed-4")]
    public void Fast() => ShowTheTime(_time.ChangeSpeedTo(4));

    /// <summary>Goes on at the fastest of the five speeds.</summary>
    [Bound("speed-5")]
    public void Fastest() => ShowTheTime(_time.ChangeSpeedTo(TimeControls.FastestSpeed));

    /// <summary>
    /// Runs what was typed into the console's entry and shows the line and what it was answered with. An
    /// empty entry runs nothing and leaves the transcript as it was.
    /// </summary>
    [Bound("run")]
    public void Run()
    {
        if (Entry.Length == 0)
        {
            return;
        }

        Show("> " + Entry);
        Show(_run(Entry));
    }

    /// <summary>
    /// Submits the value typed beside the tunable named in the panel, and shows what the change was answered
    /// with. A panel with no tunable named submits nothing.
    /// </summary>
    [Bound("set")]
    public void Set()
    {
        if (Tunable.Length == 0)
        {
            Answer = "Name the tunable to change.";
            return;
        }

        Answer = _change(Tunable, Value);
    }

    /// <summary>Shows one more line in the console's transcript, oldest line first out.</summary>
    internal void Show(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        _lines.Enqueue(line);
        if (_lines.Count > LinesOfTheTranscript)
        {
            _lines.Dequeue();
        }

        Transcript = string.Join('\n', _lines);
    }

    private void ShowTheTime(long tick)
    {
        var how = _time.Paused ? "held" : "running";
        State = string.Create(
            CultureInfo.InvariantCulture,
            $"Tick {tick}, {how} at speed {_time.Speed} ({_time.TicksPerSecond} ticks a second)");
    }
}
