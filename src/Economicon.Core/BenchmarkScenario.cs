// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// A benchmark scenario for <c>econ bench</c>: a tick to run a stated number of times after a stated warm-up,
/// under a name of the form <c>pack:name</c> and with a budget of its own. The engine's scenarios and a mod's
/// are declared the same way.
/// </summary>
public sealed class BenchmarkScenario
{
    private readonly Func<TimeProvider, Action<long>> _start;
    private readonly int _bytesAllowedPerTick;
    private readonly int? _mostMeasuredTicks;

    /// <summary>Declares a scenario; nothing runs until it is started.</summary>
    /// <param name="name">The scenario's name, <c>pack:name</c>.</param>
    /// <param name="warmUpTicks">Ticks run before the measured ones and not measured.</param>
    /// <param name="measuredTicks">Ticks whose time and allocation are measured.</param>
    /// <param name="budget">What a measured tick may cost.</param>
    /// <param name="start">
    /// Makes the scenario new for one pass and returns its tick, which is handed the tick's number from 0 for
    /// the first warm-up tick. It is handed the host's clock, the only one a scenario may read: a profiler it
    /// makes takes that clock.
    /// </param>
    public BenchmarkScenario(
        string name, int warmUpTicks, int measuredTicks, TickBudget budget, Func<TimeProvider, Action<long>> start)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(start);
        // The one rule the engine has for a name a pack brings (NamespacedId), so a scenario's name is an ID
        // like any other and a mod reads the same reason the engine would.
        var reason = NamespacedId.ReasonItIsNotAnId(name);
        if (reason is not null)
        {
            throw new ArgumentException(
                $"Benchmark scenario '{name}' must be named 'pack:name': {reason}.", nameof(name));
        }

        // The median of no tick is no number.
        ArgumentOutOfRangeException.ThrowIfNegative(warmUpTicks);
        ArgumentOutOfRangeException.ThrowIfLessThan(measuredTicks, 1);

        Name = name;
        WarmUpTicks = warmUpTicks;
        MeasuredTicks = measuredTicks;
        Budget = budget;
        _start = start;
    }

    public string Name { get; }

    public int WarmUpTicks { get; }

    public int MeasuredTicks { get; }

    public TickBudget Budget { get; }

    /// <summary>
    /// Whether the pass must keep measuring past <see cref="MeasuredTicks"/>, asked between ticks once that
    /// many have been measured and again after each further one, up to <see cref="MostMeasuredTicks"/>. A
    /// scenario whose measured window has to contain an event of its own that comes on a cadence of its own -
    /// a simulation's periodic heavy tick or autosave, which a fast renderer can outrun - cannot state that
    /// window as a count of ticks, because how many of its ticks the event takes differs by machine
    /// (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>). It is asked inside the pass's byte count, as
    /// <see cref="BeforeEachTick"/> runs, so it must allocate nothing. None when the scenario's measured
    /// ticks are a count, which is the default.
    /// </summary>
    public Func<bool>? MoreMeasuredTicksNeeded { get; init; }

    /// <summary>
    /// The most measured ticks one pass may run, which is <see cref="MeasuredTicks"/> unless the scenario
    /// extends its window with <see cref="MoreMeasuredTicksNeeded"/>. A pass that reaches this many without
    /// the event it was waiting for stops here and reports what it measured; it is the scenario's own
    /// <see cref="Faults"/> that says the event never came.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer than <see cref="MeasuredTicks"/>, which would shorten the window the scenario states.
    /// </exception>
    public int MostMeasuredTicks
    {
        get => _mostMeasuredTicks ?? MeasuredTicks;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MeasuredTicks);

            _mostMeasuredTicks = value;
        }
    }

    /// <summary>
    /// The bytes a measured tick of this scenario may allocate on its own thread. None by default, which is
    /// the bench's rule: a tick that allocates fails the scenario, exactly, with no tolerance. A scenario
    /// states an allowance only where the work it measures cannot reach zero on the runtime the engine is
    /// built for, and then only the bytes it cannot avoid - a regression that allocated per element, per row
    /// or on the large object heap is far past such an allowance and still fails. The engine's field-image
    /// scenario is the only one that states one (<c>EngineSuite</c>; Q1 of
    /// work/m2-field-images/questions.md, chosen by the session under the owner's overnight delegation and
    /// waiting on his review).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer bytes than none, which would be stricter than the rule this is an exception to.
    /// </exception>
    public int BytesAllowedPerTick
    {
        get => _bytesAllowedPerTick;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);

            _bytesAllowedPerTick = value;
        }
    }

    /// <summary>
    /// What the latest pass of the scenario produced, as text for the report: the sum a measured loop left
    /// behind, say, which says the ticks really ran and nothing in them was elided. <c>econ bench</c> reads it
    /// once, after the pass, so nothing it does is measured. None when the scenario says nothing beyond its
    /// times, which is the default. A <see cref="Fixed64"/> goes in it as its own decimal text.
    /// </summary>
    public Func<string>? Produced { get; init; }

    /// <summary>
    /// The bytes the latest pass's ticks have allocated so far on threads other than the one that runs them.
    /// A thread's count can be read by that thread alone, so a scenario whose tick hands work to a job
    /// scheduler counts its workers' bytes itself. <c>econ bench</c> reads this before and after the measured
    /// ticks and holds the difference, with the tick thread's own bytes, to the zero-byte rule. None when the
    /// tick runs on its own thread alone, which is the default.
    /// </summary>
    public Func<long>? AllocatedOnOtherThreads { get; init; }

    /// <summary>
    /// What the scenario puts in place before each tick, warm-up and measured alike, handed the tick's
    /// number: the events, input or rows the tick is to work through. It runs outside the time the tick is
    /// measured by, because preparing is not the work a budget is a promise about, and inside the byte count,
    /// because nothing a measured tick's thread does may allocate. None when the tick needs nothing put in
    /// place, which is the default.
    /// </summary>
    public Action<long>? BeforeEachTick { get; init; }

    /// <summary>
    /// The parallel work the scenario's tick does, for the report to carry beside its times. None when the
    /// scenario says nothing about it, which is the default.
    /// </summary>
    public ParallelWork? ParallelWork { get; init; }

    /// <summary>
    /// A limit on the scenario's median as a share of another scenario's, measured earlier in the same pass.
    /// None when the scenario's own budget is its only limit, which is the default.
    /// </summary>
    public MedianLimit? MedianLimit { get; init; }

    /// <summary>
    /// The scenario, measured earlier in the same pass, that this one's times are reported as a difference
    /// from - the median, 99th percentile and maximum this scenario's tick costs over that one's - and the
    /// most its median may add. None when the scenario's times stand on their own, which is the default.
    /// </summary>
    public AddedCostLimit? AddedCostLimit { get; init; }

    /// <summary>
    /// Whether the scenario's measured ticks may allocate. A tick of a simulation allocates nothing, because
    /// a collection is a hitch, so this is <see langword="false"/> and <c>econ bench</c> fails a tick scenario
    /// on a single byte past its <see cref="BytesAllowedPerTick"/>. A scenario that measures loading sets it:
    /// loading runs as a background job and never inside a tick (docs, design section 4.2), so its bytes are
    /// reported and no rule judges them, whatever allowance it states.
    /// </summary>
    public bool MayAllocate { get; init; }

    /// <summary>
    /// Whether the thread the scenario's ticks run on must allocate nothing even where
    /// <see cref="MayAllocate"/> leaves the pass's bytes unjudged. A drawn scenario that loads while it draws
    /// sets both: reading a file, decoding a picture and rasterizing a glyph allocate on the threads they run
    /// on, which is where they belong (docs, design section 4.2), and the frame thread still allocates not
    /// one byte (work/m4-frame-bench/goal.md, "Loading and refill remain inside the measured proof"). The
    /// bytes judged are the tick thread's own, read apart from the ones the scenario counts on its other
    /// threads (<see cref="AllocatedOnOtherThreads"/>). <see langword="false"/> by default, where
    /// <see cref="MayAllocate"/> alone decides.
    /// </summary>
    public bool TickThreadMustAllocateNothing { get; init; }

    /// <summary>
    /// Whole numbers the latest pass left behind, each under a name the scenario gives it: how often
    /// something happened that the times do not show, such as how many times a store was hashed. Each is a
    /// field of its own in the report, a number where <see cref="Produced"/> is text. <c>econ bench</c> reads
    /// it once, after the pass, so nothing it does is measured. None when the scenario counts nothing, which
    /// is the default.
    /// </summary>
    public Func<IReadOnlyDictionary<string, long>>? Counts { get; init; }

    /// <summary>
    /// What the last measured tick of the latest pass reported about itself, as one JSON object, which
    /// <c>econ bench --json</c> carries nested under the scenario. A rendering scenario answers with its
    /// frame report, so a reader of the report sees what the frame drew and not only how long it took
    /// (work/m4-render-core/goal.md, <c>Visibility</c>). <c>econ bench</c> reads it once, after the pass, so
    /// building the JSON is not measured, and the tick itself never builds it. None when the scenario reports
    /// nothing about its last tick, which is the default.
    /// </summary>
    public Func<string>? LastTickJson { get; init; }

    /// <summary>
    /// What each system of the world the latest pass ran took, tick by tick, in the clock's own units.
    /// <c>econ bench</c> reads it once after the pass, as it reads <see cref="Produced"/>, so nothing it does
    /// is measured, and takes the numbers it reports from the raw times itself. None for a scenario that runs
    /// no world, which is the default; a scenario that runs one answers with <c>WorldSystemTimes.Of</c>
    /// (Economicon.Sim), whether it is the engine's or a mod's.
    /// </summary>
    public Func<IReadOnlyList<ScenarioSystemTimes>>? Systems { get; init; }

    /// <summary>
    /// What the world the latest pass ran held when the pass ended, as hashes: its final state hash and each
    /// store's hash. <c>econ bench</c> reads it once after the pass, as it reads <see cref="Produced"/>, so
    /// nothing it does is measured. None for a scenario that runs no world, which is the default; a scenario
    /// that runs one answers with <c>WorldStateHashes.Of</c> (Economicon.Sim), whether it is the engine's or
    /// a mod's.
    /// </summary>
    public Func<ScenarioStateHashes>? StateHashes { get; init; }

    /// <summary>
    /// The snapshots the latest pass of the scenario took, in the order it took them, for the report to carry
    /// beside its times. <c>econ bench</c> reads it once, after the pass, as it reads <see cref="Produced"/>,
    /// so nothing it does is measured: a scenario whose saves are written on another thread may wait here for
    /// the last of them. None for a scenario that saves nothing, which is the default.
    /// </summary>
    public Func<IReadOnlyList<ScenarioSave>>? Saves { get; init; }

    /// <summary>
    /// What the latest pass of the scenario was measured under beyond the machine, as one line: the facts
    /// that decide whether two runs of this name measured the same work, such as the GPU backend the frames
    /// were drawn on, the size of the frame and the frames it left in flight. <c>econ bench</c> reads it
    /// once, after the pass, as it reads <see cref="Produced"/> - a scene knows which backend it drew on only
    /// once its device exists - and stores the baseline under it, so a run of unlike work has no baseline
    /// rather than being judged against one that measured something else
    /// (work/m4-frame-bench/goal.md, *Owner-PC baselines*). None when the scenario's name and the machine are
    /// the whole identity, which is the default and what every scenario measured before this existed keeps.
    /// </summary>
    public Func<string>? MeasuredUnder { get; init; }

    /// <summary>
    /// Whether a difference from the baseline stored for this scenario fails it rather than only being
    /// reported. An acceptance suite sets it, so its rows are held to the history of the machine they run on;
    /// every other scenario leaves it <see langword="false"/> and a difference from its baseline is
    /// information (<c>econ bench</c>, <c>--against</c> is how a slowdown is judged otherwise). The shares a
    /// difference is read against are the bench's and no scenario sets them
    /// (work/m4-frame-bench/goal.md, *Owner-PC baselines*).
    /// </summary>
    public bool JudgedAgainstItsBaseline { get; init; }

    /// <summary>
    /// Whether the scenario's ticks are so short that the rest of the machine moves them by more than a
    /// baseline difference is read against, so an acceptance suite leaves <see cref="JudgedAgainstItsBaseline"/>
    /// off for it. Its budget and its bytes still fail it, and its baseline is still stored and the difference
    /// reported. A nightly run and <c>--against</c> judge it as any other. <see langword="false"/> by default.
    /// </summary>
    public bool TimesTooSmallToJudgeAgainstABaseline { get; init; }

    /// <summary>
    /// Whether the scenario's frames are judged on the engine's own CPU frame - from the frame's start to its
    /// submission, with the waits for the GPU and for the display taken out - rather than on the intervals
    /// between its frames' completions. A drawn scene that presents into a visible window declares it,
    /// because those intervals are then the screen's refresh rate and no measure of the engine at all: the
    /// scene would read the same whatever its frames cost, up to the refresh. The intervals are reported
    /// beside the judged times either way, and a baseline is stored under the clock it was taken on, so a
    /// scene measured both ways is never read against itself. A scenario that draws nothing is timed on the
    /// host clock whatever it declares. <see langword="false"/> by default.
    /// </summary>
    public bool TimedOnTheCpuFrameLessItsWaits { get; init; }

    /// <summary>
    /// What the scenario itself found wrong with the latest pass, one line each: a promise about the pass
    /// that only the scenario can check, such as a garbage collection its budget does not allow. Each line
    /// fails the scenario, as a broken time budget does. <c>econ bench</c> reads it once, after the pass, as
    /// it reads <see cref="Produced"/>, so nothing it does is measured; an A/B comparison judges the
    /// difference between two builds and does not read it. None for a scenario with nothing of its own to
    /// check, which is the default.
    /// </summary>
    public Func<IReadOnlyList<string>>? Faults { get; init; }

    /// <summary>
    /// What the publications of the world the latest pass ran cost it: the copy's time tick by tick, the
    /// rows and bytes it handed over, and both sides' wait counts (design section 4.2, where the frame never
    /// waits for the sim). <c>econ bench</c> reads it once after the pass, as it reads
    /// <see cref="Produced"/>, so nothing it does is measured, and takes the numbers it reports from the raw
    /// values itself. None for a scenario whose world has no publication, which is the default.
    /// </summary>
    public Func<ScenarioPublications>? Publications { get; init; }

    /// <summary>
    /// Writes the pictures the scenario can draw of what its latest pass left behind, into the folder it is
    /// handed: a scenario that drew text writes its glyph atlas's pages there, so whoever reads the report
    /// can open them and see what was cached (work/m4-text/goal.md, <c>Visibility</c>).
    /// <c>econ bench --pictures &lt;folder&gt;</c> asks for them once, after the pass and before it reads
    /// <see cref="LastTickJson"/>, so the paths the writing left behind are in what the scenario reports and
    /// nothing the writing costs is measured. The folder is there already, and the names of the files in it
    /// are the scenario's own. None for a scenario with no picture to draw, which is the default.
    /// </summary>
    public Action<string>? WritePictures { get; init; }

    /// <summary>
    /// Saves a picture of what the latest pass drew, at the path <c>econ bench --pictures</c> chose for it,
    /// and answers with the path it really wrote, so the report names a file that is there. <c>econ bench</c>
    /// calls it once, after the pass, as it reads <see cref="Produced"/>, so nothing it does is measured: a
    /// scenario whose pictures are encoded on another thread may wait here for the last of them. None for a
    /// scenario that draws nothing, which is the default.
    /// </summary>
    public Func<string, string>? SavePicture { get; init; }

    /// <summary>Makes the scenario new for one pass and returns its tick.</summary>
    public Action<long> Start(TimeProvider time) => _start(time);

    /// <summary>
    /// The same scenario measured under another name, over a longer window and against another budget: the
    /// same tick, the same warm-up and the same reporting, with <paramref name="before"/> run before its own
    /// start. An acceptance suite runs the scenes other suites declare over a window and a budget of its
    /// own, and a mod's suite may do the same (work/m4-frame-bench/progress.md, T5). The warm-up is kept
    /// rather than taken, because a scene whose loading, upload or refill lands on a frame counted from its
    /// start would miss its measured window under a longer one.
    /// </summary>
    /// <param name="name">The name to measure it under, <c>pack:name</c>.</param>
    /// <param name="measuredTicks">Ticks whose time and allocation are measured; at least this scenario's.</param>
    /// <param name="budget">What a measured tick may cost under that name.</param>
    /// <param name="before">
    /// Run on the pass's own thread before the scenario starts, for whatever the other suite's pass left
    /// behind: a scene that owns a window or a graphics device cannot stand beside another one.
    /// </param>
    /// <param name="lastTickJson">
    /// What the pass reports about its last tick under this name, where the suite measuring it has something
    /// of its own to say - the load the ticks ran beside, say. None keeps the scenario's own
    /// (<see cref="LastTickJson"/>).
    /// </param>
    /// <param name="faults">
    /// What fails the pass under this name, where the suite measuring it judges something of its own beside
    /// the scenario's. None keeps the scenario's own (<see cref="Faults"/>).
    /// </param>
    /// <param name="measuredUnder">
    /// What the pass was measured under beyond the machine when measured under this name, where the suite
    /// measuring it changes the shape - another window, another queue depth or a load beside it. None keeps
    /// the scenario's own (<see cref="MeasuredUnder"/>).
    /// </param>
    /// <param name="judgedAgainstItsBaseline">
    /// Whether a difference from the baseline stored under this name fails the row, which an acceptance suite
    /// sets for its own rows (<see cref="JudgedAgainstItsBaseline"/>). The scenario's own setting otherwise.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">No measured tick at all.</exception>
    /// <remarks>
    /// A suite may name a shorter window than the scenario's own, because the window is a fact about the
    /// machine the scene was written for and not about the work it does: the same full-size scene measured
    /// over fewer frames is what a machine with no GPU of its own can run in a night
    /// (work/m4-frame-bench/progress.md, T9). A shorter window is a new identity either way, since
    /// <paramref name="measuredUnder"/> names the frames it measured, so no run is read against a baseline of
    /// a longer one.
    /// </remarks>
    public BenchmarkScenario MeasuredAs(
        string name, int measuredTicks, TickBudget budget, Action before,
        Func<string>? lastTickJson = null, Func<IReadOnlyList<string>>? faults = null,
        Func<string>? measuredUnder = null, bool judgedAgainstItsBaseline = false)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(measuredTicks);

        var start = _start;
        return new BenchmarkScenario(
            name,
            WarmUpTicks,
            measuredTicks,
            budget,
            time =>
            {
                before();
                return start(time);
            })
        {
            // Every property the declaring suite set, so what the acceptance reports of a scene is what the
            // scene itself reports. A property added above and not here would be silently dropped from an
            // acceptance row, which is why the copy lives beside them.
            MoreMeasuredTicksNeeded = MoreMeasuredTicksNeeded,
            MostMeasuredTicks = _mostMeasuredTicks is { } most && most > measuredTicks ? most : measuredTicks,
            BytesAllowedPerTick = _bytesAllowedPerTick,
            Produced = Produced,
            AllocatedOnOtherThreads = AllocatedOnOtherThreads,
            BeforeEachTick = BeforeEachTick,
            ParallelWork = ParallelWork,
            MedianLimit = MedianLimit,
            AddedCostLimit = AddedCostLimit,
            MayAllocate = MayAllocate,
            TickThreadMustAllocateNothing = TickThreadMustAllocateNothing,
            Counts = Counts,
            LastTickJson = lastTickJson ?? LastTickJson,
            Systems = Systems,
            StateHashes = StateHashes,
            Saves = Saves,
            Faults = faults ?? Faults,
            MeasuredUnder = measuredUnder ?? MeasuredUnder,
            JudgedAgainstItsBaseline = judgedAgainstItsBaseline || JudgedAgainstItsBaseline,
            TimesTooSmallToJudgeAgainstABaseline = TimesTooSmallToJudgeAgainstABaseline,
            TimedOnTheCpuFrameLessItsWaits = TimedOnTheCpuFrameLessItsWaits,
            Publications = Publications,
            WritePictures = WritePictures,
            SavePicture = SavePicture,
        };
    }
}
