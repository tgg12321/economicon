// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The opening <c>engine:screen-open-under-load</c> measures: a screen of 5,000 widgets written in a pack's
/// layout file, read, checked and built into a widget tree of its own on a thread of its own while frames of
/// <c>table-load</c> keep running, and laid out and drawn whole on every frame after that (goal.md of
/// work/m5-layout-files, <c>Performance</c>).
///
/// Everything a frame does not have to do happens off it: the reading, the parsing, every check of the pack's
/// widgets, bindings and references, and the building of the widgets run on the reading thread, and the frame
/// thread takes the built tree only once it is there. A frame never waits for it, which is what the frames run
/// between the request and the screen's first frame say.
/// </summary>
internal sealed class ScreenOpenUnderLoad : IDisposable
{
    /// <summary>The widgets the screen the goal names holds, the column and its rows included.</summary>
    public const int Widgets = 5_000;

    /// <summary>The most the goal allows between the request and the screen's first frame.</summary>
    public static readonly TimeSpan OpenLimit = TimeSpan.FromMilliseconds(250);

    // The text's size in pixels, as the table load draws its cells at: nothing about a size changes what the
    // reading costs, and one size across the load scenes keeps the frames comparable.
    private const int PixelSize = 8;

    // A folder of this scenario's own, under the machine's temporary folder: BenchPackFixture writes and
    // removes beneath this prefix and refuses anything else (CLAUDE.md, on deleting files).
    private const string FolderPrefix = "economicon-bench-screen-open";

    // The rate the scene paces its frames at: design section 9's 144 frames a second, which is the rate the
    // goal's 250 ms and 13.9 ms are written for. A frame never starts earlier than its slot; a frame that
    // overran its own takes the next one late, and nothing is owed back.
    private const int FramesASecond = 144;

    // How long the reading thread waits for the request before giving the pass up as abandoned.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _time;
    private readonly TableLoad _tableLoad;
    private readonly ScreenLibrary _screens;
    private readonly UiDrawList _list;
    private readonly IFontFace _face;
    private readonly DefTypeRegistry _defTypes;
    private readonly ImmutableArray<string> _sources;
    private readonly Thread _reader;
    private readonly int _widgets;
    private readonly long _requestsOnFrame;
    private readonly (int Width, int Height) _area;

    // The pacing's own condition and the slot it waits out, in the machine clock's timestamps. The condition
    // is made once: a frame builds no delegate of its own.
    private readonly Func<bool> _slotIsOver;
    private readonly long _frameSlot;

    // Set by the frame thread and read by the reader, and the other way about: every one of them is written
    // once and read through Volatile, so neither thread waits for the other at any point.
    private volatile bool _requested;
    private volatile bool _stopping;
    private volatile WidgetTree? _built;
    private volatile int _readerThread;
    private volatile int _faults;

    private long _requestedAt;
    private long _readFrom;
    private long _readTo;
    private long _builtAt;
    private long _openingFrameFrom;
    private long _openedAt;
    private long _framesWhileReading;

    // The machine's clock, not the pass's: a pass clock may stand still (EngineSuiteTests), and a scene
    // paced by one that does would never let a frame run.
    private long _nextFrameAt;
    private long _framesOfTheScreen;
    private int _widgetsBuilt;

    // The tree the frames draw: an empty one until a frame takes the one the reading thread built.
    private WidgetTree _tree = new();

    /// <summary>
    /// The scene at <paramref name="widgets"/> widgets over a table load of <paramref name="size"/>, with the
    /// screen requested on the first measured frame: the request belongs inside the window the bench times,
    /// because what is measured is the frames the opening runs beside.
    /// </summary>
    /// <param name="time">The clock the pass measures with, which a test may hold still.</param>
    /// <param name="widgets">The widgets the screen's layout file declares.</param>
    /// <param name="size">The table load the screen opens over.</param>
    /// <param name="face">The font the screen's text is measured and drawn in.</param>
    /// <param name="warmUpFrames">The frames before the measured ones, the last of which requests nothing.</param>
    /// <param name="measuredFrames">The frames the bench times.</param>
    /// <param name="sortEveryFrames">How often the table load underneath re-sorts.</param>
    /// <param name="folder">
    /// Where the pack is, which is <see cref="Folder"/> for the measured scenario. Writing it removes
    /// whatever is there, so it must be a folder of this scene's own: under the machine's temporary folder,
    /// named with the fixture's prefix.
    /// </param>
    public ScreenOpenUnderLoad(
        TimeProvider time,
        int widgets,
        TableLoadSize size,
        IFontFace face,
        int warmUpFrames,
        int measuredFrames,
        int sortEveryFrames,
        string folder)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(widgets, 2, nameof(widgets));
        _time = time;
        _frameSlot = TimeProvider.System.TimestampFrequency / FramesASecond;
        _slotIsOver = () => TimeProvider.System.GetTimestamp() >= _nextFrameAt;
        _widgets = widgets;
        _face = face;
        _requestsOnFrame = warmUpFrames;
        _area = (size.AreaWidth, size.AreaHeight);
        _tableLoad = new TableLoad(time, size, face, warmUpFrames, measuredFrames, sortEveryFrames);
        _screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());

        // Room for a background and a run of text per widget, and every glyph the screen shows: the screen is
        // taller than the area it is laid out in, and a container clips nothing, so a frame may write every
        // one of them.
        _list = new UiDrawList(
            new DrawQuad[widgets + 1], new DrawGlyphRun[widgets], new LaidOutGlyph[ScreenOpenPack.GlyphsOf(widgets)]);

        (PackFolder, WrotePack) = BenchPackFixture.Written(
            folder, FolderPrefix, ScreenOpenPack.Files(widgets));
        _sources = [PackFolder];

        // Registered here, as the other loads register theirs in the start: a frame measures the reading and
        // the checking and not the registration a game does once at launch.
        _defTypes = ModuleDefTypes.Of(new PresentationDefsModule());
        _reader = new Thread(ReadCheckAndBuild) { IsBackground = true, Name = "econ bench screen reader" };
        _reader.Start();
    }

    /// <summary>The scenario's own folder for the pack every pass of it reads.</summary>
    public static string Folder => Path.Combine(Path.GetTempPath(), FolderPrefix);

    /// <summary>The folder this scene's pack is read from, its manifest at the top of it.</summary>
    public string PackFolder { get; }

    /// <summary>
    /// Whether this pass had to write the pack rather than read the one already there, which costs a pass its
    /// first reads on a PC with a virus scanner in the path (ContentReadLoad).
    /// </summary>
    public bool WrotePack { get; }

    /// <summary>The widgets the screen's first frame built, or none while no frame has opened it.</summary>
    public int WidgetsBuilt => _widgetsBuilt;

    /// <summary>The frames that ran between the request and the screen's first frame.</summary>
    public long FramesWhileReading => _framesWhileReading;

    /// <summary>The frames that laid the screen out and drew it, the first of them included.</summary>
    public long FramesOfTheScreen => _framesOfTheScreen;

    /// <summary>The thread the reading and the checking ran on, or none while they have not started.</summary>
    public int ReaderThread => _readerThread;

    /// <summary>What the screen's first frame came in at after the request, or zero while none has.</summary>
    public TimeSpan OpenedAfter =>
        _openedAt == 0 ? TimeSpan.Zero : _time.GetElapsedTime(_requestedAt, _openedAt);

    /// <summary>What the reading and the checking took on the thread of their own, or zero while unfinished.</summary>
    public TimeSpan Read => _readTo == 0 ? TimeSpan.Zero : _time.GetElapsedTime(_readFrom, _readTo);

    /// <summary>What building the widgets took on that same thread, or zero while unfinished.</summary>
    public TimeSpan Build => _builtAt == 0 ? TimeSpan.Zero : _time.GetElapsedTime(_readTo, _builtAt);

    /// <summary>What the frame the screen opened on took, table load included, or zero while none has.</summary>
    public TimeSpan OpeningFrame =>
        _openedAt == 0 ? TimeSpan.Zero : _time.GetElapsedTime(_openingFrameFrom, _openedAt);

    /// <summary>What the pass measured, for the report's one line.</summary>
    public string Produced => string.Create(
        CultureInfo.InvariantCulture,
        $"{_widgetsBuilt} widgets open {OpenedAfter.TotalMilliseconds:F0} ms after the request, {_framesWhileReading} frames drawn while the pack was read, {_framesOfTheScreen} frames of the screen{(WrotePack ? ", pack written by this pass" : string.Empty)}");

    /// <summary>
    /// One frame: the table load underneath, the built screen taken where the reading thread has just finished
    /// it, and the screen laid out and written to a draw list wherever it is open. Frames are numbered from the
    /// first warm-up frame, as the bench numbers its ticks.
    /// </summary>
    public void RunFrame(long frame)
    {
        if (frame == _requestsOnFrame)
        {
            _requestedAt = _time.GetTimestamp();
            _requested = true;
        }

        var frameFrom = _time.GetTimestamp();
        _tableLoad.RunFrame(frame);

        if (_widgetsBuilt == 0 && _requested)
        {
            if (_built is { } built)
            {
                _tree = built;
                _widgetsBuilt = built.Count - 1;
            }
            else
            {
                _framesWhileReading++;
            }
        }

        if (_widgetsBuilt > 0)
        {
            _tree.LayOut(_area.Width, _area.Height);
            _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
            _tree.WriteDrawList(_list);
            _framesOfTheScreen++;
            if (_openedAt == 0)
            {
                _openingFrameFrom = frameFrom;
                _openedAt = _time.GetTimestamp();
            }
        }
    }

    /// <summary>
    /// What happens between frames and is not measured as part of one: the table load's own rows moving and
    /// its view scrolling (<see cref="TableLoad.BeforeFrame"/>), and the wait that holds the frames to the
    /// rate a game runs them at. A game draws a frame every 6.9 ms and spends the rest of the slot on
    /// everything else; frames run flat out would cover the 250 ms the screen has to be there in with tens of
    /// thousands of them, and what they measured would be a frame thread no game has.
    /// </summary>
    public void BeforeFrame(long frame)
    {
        _tableLoad.BeforeFrame(frame);
        PaceTheFrame();
    }

    /// <summary>What the pass got wrong, each in one line, or nothing where it held every requirement.</summary>
    public IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_faults != 0)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The scenario's own pack under '{PackFolder}' did not load: {_faults} faults."));
        }

        if (_widgetsBuilt != _widgets)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The screen holds {_widgets} widgets and the pass built {_widgetsBuilt} of them."));
        }

        if (OpenedAfter > OpenLimit)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The screen's first frame came {OpenedAfter.TotalMilliseconds:F0} ms after the request, past the {OpenLimit.TotalMilliseconds:F0} ms the goal allows."));
        }

        if (_readerThread == Environment.CurrentManagedThreadId)
        {
            faults.Add("The pack was read and checked on the frame thread.");
        }

        return faults;
    }

    /// <summary>
    /// What the screen and the last frame of the pass hold, as one JSON object: the screen that is open, the
    /// widgets it holds, what the opening cost and what the frame under it laid out and drew
    /// (.claude/rules/visibility.md). Built here and nowhere else, so no measured frame pays for it.
    /// </summary>
    public string LastFrameJson
    {
        get
        {
            var bytes = new MemoryStream();
            using (var json = new Utf8JsonWriter(bytes))
            {
                json.WriteStartObject();
                json.WriteString("screen", _tree.Screen?.ToString());
                json.WriteNumber("widgets", _widgetsBuilt);
                json.WriteNumber("openNanoseconds", (long)OpenedAfter.TotalNanoseconds);
                json.WriteNumber("readNanoseconds", (long)Read.TotalNanoseconds);
                json.WriteNumber("buildNanoseconds", (long)Build.TotalNanoseconds);
                json.WriteNumber("framesWhileReading", _framesWhileReading);
                json.WriteNumber("framesOfTheScreen", _framesOfTheScreen);
                json.WriteNumber("quads", _list.Quads.Length);
                json.WriteNumber("glyphRuns", _list.GlyphRuns.Length);
                json.WriteNumber("glyphs", _list.Glyphs.Length);
                json.WritePropertyName("under");
                json.WriteRawValue(_tableLoad.LastFrameJson);
                json.WriteEndObject();
            }

            return Encoding.UTF8.GetString(bytes.ToArray());
        }
    }

    /// <summary>
    /// The whole numbers the pass leaves behind: what the opening cost, what the reading took beside the
    /// frames, the widgets built, and the frames of each sort, beside the table load's own
    /// (.claude/rules/visibility.md). Read after a pass, never by a frame.
    /// </summary>
    public IReadOnlyDictionary<string, long> Counts()
    {
        var counts = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["openNanoseconds"] = (long)OpenedAfter.TotalNanoseconds,
            ["readNanoseconds"] = (long)Read.TotalNanoseconds,
            ["buildNanoseconds"] = (long)Build.TotalNanoseconds,
            ["openingFrameNanoseconds"] = (long)OpeningFrame.TotalNanoseconds,
            ["widgetsBuilt"] = _widgetsBuilt,
            ["framesWhileReading"] = _framesWhileReading,
            ["framesOfTheScreen"] = _framesOfTheScreen,
        };
        foreach (var count in _tableLoad.Counts())
        {
            counts[count.Key] = count.Value;
        }

        return counts;
    }

    public void Dispose()
    {
        // The reader is waiting for a request that is not coming if the pass never reached its first measured
        // frame, so it is told to stop rather than waited out.
        _stopping = true;
        _reader.Join(GiveUpAfter);
    }

    // The wait that holds a frame to its slot: the clock reaching it is the condition, and the wait gives the
    // rest of the slot back to the machine rather than spinning it out, because the owner games on this PC
    // while a pass runs (CLAUDE.md). The waiting is coarser than a slot, so a frame may start late; it never
    // starts early, which is what the pacing is for.
    private void PaceTheFrame()
    {
        SpinWait.SpinUntil(_slotIsOver);
        _nextFrameAt = TimeProvider.System.GetTimestamp() + _frameSlot;
    }

    // The reading thread: it waits for the request, then opens the pack, parses its layout file, runs every
    // check of the screen library's own stage and builds the widgets. None of this touches the tree the frames
    // draw, so a frame runs beside all of it. Building was most of the frame the screen opened on, 13 of 18 ms
    // with the first run's compiling in it, which is why no frame does it
    // (work/m5-layout-files/progress.md, T10).
    private void ReadCheckAndBuild()
    {
        if (!SpinWait.SpinUntil(() => _requested || _stopping, GiveUpAfter) || _stopping)
        {
            return;
        }

        _readerThread = Environment.CurrentManagedThreadId;
        var started = _time.GetTimestamp();
        using var packs = PackSet.Open(_sources);
        var load = ContentLoad.Of(packs, _defTypes, new RuleValueCatalogue([]), _screens.Load);
        _faults = load.Errors.Length;
        _readFrom = started;
        _readTo = _time.GetTimestamp();
        if (_faults > 0)
        {
            // A load with faults publishes no screen, so there is none to build and the pass says why.
            return;
        }

        var tree = new WidgetTree();
        _screens.Open(tree, new NamespacedId(ScreenOpenPack.Screen), _face, PixelSize);
        _builtAt = _time.GetTimestamp();
        _built = tree;
    }
}
