// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Cli;

/// <summary>
/// The engine's presentation acceptance suite, <c>presentation-acceptance</c>: the one entry point that
/// measures every drawn scene the epic covers, from both of the suites that declare them, over the
/// acceptance's own window and beside the heaviest world the engine runs
/// (work/m4-frame-bench/goal.md, "One documented presentation acceptance run covers the drawn workloads").
/// The scenes are the declaring suites' own, measured under this suite's pack: every existing scenario name
/// still states its own window and its own command still runs it.
/// </summary>
/// <remarks>
/// A suite of its own rather than more rows of <see cref="PresentationSuite"/>, because the inventory spans
/// two suites - <c>engine-render</c> declares the sprite and art scenes - and <c>econ bench</c> runs the rows
/// whose pack is the suite it was asked for. Its rows carry names of their own so each can hold a baseline of
/// its own: the acceptance window is a different workload from the scene's own shorter one and the two must
/// not share an identity (goal.md, *Decisions already made*).
/// </remarks>
/// <param name="framesInFlight">
/// The frames the scenes may leave in flight, which <c>econ bench --frames-in-flight</c> sets, as it does for
/// the presentation suite's own rows.
/// </param>
/// <param name="traceFences">Whether the scenes trace every fence the GPU signals (<c>--trace-fences</c>).</param>
/// <param name="drawnScenesFromTheCaller">
/// Drawn scenes the caller hands in, measured in this inventory after the engine's own and under the same
/// window, budget and load: a mod's drawn scene reaches the acceptance the way a mod's scenario reaches
/// <c>econ bench</c>, handed in-process until the mod loader exists (M6), so no engine file names a mod
/// (work/m4-frame-bench/goal.md, "A caller hands the mod's registration in-process"). None by default, which
/// is what the <c>econ</c> binary itself hands in.
/// </param>
/// <param name="nightly">
/// Whether the pass is the nightly one (<c>econ bench --nightly</c>), which measures every scene of the
/// inventory over <see cref="NightlyFrames"/> instead of <see cref="MeasuredFrames"/>. Nothing else about a
/// scene changes: the same full-size workloads, the same frame, the same simulation beside it.
/// </param>
public sealed class PresentationAcceptance(
    int framesInFlight = PresentationSuite.HostFramesInFlight, bool traceFences = false, bool nightly = false,
    IReadOnlyList<BenchmarkScenario>? drawnScenesFromTheCaller = null)
    : IDisposable
{
    /// <summary>The suite's name: the pack part of every scenario it measures.</summary>
    public const string Name = "presentation-acceptance";

    /// <summary>
    /// The measured frames every drawn acceptance scene runs: the 10,000 the epic asks of each of them,
    /// rounded up to a whole power of two, which is what the two scenes composed for this goal already run
    /// (<see cref="FrameLoad.Measured"/>).
    /// </summary>
    public const int MeasuredFrames = 10_240;

    /// <summary>
    /// The measured frames every drawn acceptance scene runs under the nightly policy. The machines the
    /// nightly runs on have no GPU: every frame of the combined scene is rasterized on four shared cores, and
    /// the whole inventory over the owner's window takes longer than a night. This window is a twentieth of
    /// it, which keeps the whole inventory inside the job's own limit while every workload stays full size -
    /// the sprites, the mesh instances, the glyphs, the frame's own 2,560 by 1,440 and the heaviest world
    /// turning beside it (work/m4-frame-bench/progress.md, T9). A frame that allocates allocates on every
    /// frame, so the zero-byte rule is as exact over this window as over the longer one.
    /// </summary>
    public const int NightlyFrames = 512;

    // The epic's frame: a game at 144 fps has 6.9 ms and no frame may take over twice it
    // (goal.md, *Performance*; design section 9). Every acceptance row is held to these and to whatever
    // stricter figure the scene it measures already states, so no row is looser than the scene it came from.
    private static readonly TimeSpan AcceptancePercentile99 = TimeSpan.FromMilliseconds(6.9);
    private static readonly TimeSpan AcceptanceMaximum = TimeSpan.FromMilliseconds(13.9);

    // The drawn inventory, in the order one pass runs it: the heaviest world first, because the heaviest
    // simulation runs beside every row after it; then the two scenes the engine's rendering suite declares,
    // then the presentation suite's own load shapes - the lit planet among them, after the two mesh scenes it
    // belongs with (work/lit-planets/progress.md, T8) - and the composed frame after them, which draws all of
    // them at once (progress.md, T5). Then the interface's own drawn shapes and, last, the composed
    // interface frame, which draws a whole game screen at once (work/m5-acceptance/progress.md, T3).
    //
    // Of the rows that have both a frame and a tick - layout and binding - the frame is the one here: the
    // acceptance is about what a game's frame costs, and the tick rows keep their own commands and budgets
    // under their own suite.
    private static readonly string[] TheDrawnInventory =
    [
        PresentationSuite.HeaviestWorldName,
        EngineSuite.SpritesLoadName,
        EngineSuite.ArtLoadName,
        $"{PresentationSuite.Name}:mesh-load",
        $"{PresentationSuite.Name}:mesh-upload",
        PresentationSuite.PlanetLoadName,
        PresentationSuite.TextLoadName,
        PresentationSuite.TextLoadRefillName,
        PresentationSuite.FrameLoadName,
        PresentationSuite.LayoutLoadFrameName,
        PresentationSuite.TableLoadName,
        PresentationSuite.WidgetsLoadName,
        PresentationSuite.TypingLoadName,
        PresentationSuite.ThemeSwitchName,
        PresentationSuite.ChartLoadName,
        PresentationSuite.BindLoadName,
        PresentationSuite.UiFrameLoadName,
    ];

    private readonly BenchmarkScenario[] _fromTheCaller = [.. drawnScenesFromTheCaller ?? []];

    private readonly EngineSuite _engine = new();

    private readonly PresentationSuite _presentation =
        new() { FramesInFlight = framesInFlight, TraceFences = traceFences };

    private HeaviestSimulation? _beside;

    /// <summary>
    /// The scenes one acceptance pass must measure, by the names it measures them under: the engine's own
    /// inventory and whatever drawn scenes the caller handed in. A pass that measured fewer of them is not an
    /// acceptance, and <c>econ bench</c> fails it naming what was missing: the goal asks for one entry point
    /// that runs the complete inventory with no omissions.
    /// </summary>
    public IReadOnlyList<string> RequiredScenes =>
        [.. TheDrawnInventory.Select(AcceptanceNameOf), .. _fromTheCaller.Select(AcceptanceNameOfACallersScene)];

    /// <summary>The suite's scenarios, in the order a pass runs them. Nothing of them runs until one starts.</summary>
    public BenchmarkScenario[] Scenarios()
    {
        var declared = new Dictionary<string, BenchmarkScenario>(StringComparer.Ordinal);
        foreach (var scenario in _engine.Scenarios())
        {
            declared[scenario.Name] = scenario;
        }

        foreach (var scenario in _presentation.Scenarios())
        {
            declared[scenario.Name] = scenario;
        }

        // A scene of the inventory that neither suite declares any more is left out here and reported as the
        // missing scene it is, rather than throwing out of the middle of a pass: the suite's required
        // inventory is what a run is judged complete against (RequiredScenes).
        var acceptance = new List<BenchmarkScenario>(TheDrawnInventory.Length + _fromTheCaller.Length);
        foreach (var name in TheDrawnInventory)
        {
            if (declared.TryGetValue(name, out var scene))
            {
                acceptance.Add(AtTheAcceptancesShape(scene, AcceptanceNameOf(name)));
            }
        }

        // The caller's own scenes last, after every scene the engine declares: a scene owns a window and a
        // graphics device, and each row's own start releases what the row before it left behind
        // (AtTheAcceptancesShape).
        foreach (var scene in _fromTheCaller)
        {
            acceptance.Add(AtTheAcceptancesShape(scene, AcceptanceNameOfACallersScene(scene)));
        }

        return [.. acceptance];
    }

    /// <summary>
    /// The required scenes this run would measure none of, named in one line, or none when it would measure
    /// every one of them. A scene goes missing when neither suite declares it any more or when
    /// <c>--only</c> leaves it out, and a pass that measures fewer than the whole inventory is not an
    /// acceptance (goal.md, "runs the complete inventory without omissions").
    /// </summary>
    /// <param name="scenarios">The scenarios of this suite the pass was handed.</param>
    /// <param name="only">The scenario names <c>--only</c> asked for, empty for all of them.</param>
    public string? ScenesItWouldMiss(IReadOnlyList<BenchmarkScenario> scenarios, IReadOnlyList<string> only)
    {
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(only);

        var measured = new HashSet<string>(StringComparer.Ordinal);
        foreach (var scenario in scenarios)
        {
            if (only.Count == 0 || only.Contains(scenario.Name, StringComparer.Ordinal))
            {
                measured.Add(scenario.Name);
            }
        }

        var missing = new List<string>();
        foreach (var required in RequiredScenes)
        {
            if (!measured.Contains(required))
            {
                missing.Add(required);
            }
        }

        return missing.Count == 0 ? null : string.Join(", ", missing);
    }

    /// <summary>Closes the window or GPU device of the latest pass of either suite and shuts SDL down.</summary>
    public void Dispose()
    {
        _beside?.Dispose();
        _beside = null;
        _presentation.Dispose();
        _engine.Dispose();
    }

    // A scene's acceptance name keeps the scene's own name and takes this suite's pack, so a reader of a
    // report can tell which scene a row measured whichever suite declared it.
    private static string AcceptanceNameOf(string declaredName) =>
        $"{Name}:{declaredName[(declaredName.IndexOf(':', StringComparison.Ordinal) + 1)..]}";

    // A caller's scene keeps its own pack inside the acceptance's, where an engine scene drops its pack: the
    // engine owns the two packs its scenes come from and their rows are what this machine's baselines are
    // already stored under, while a caller's pack is the only thing telling two mods' scenes of one name
    // apart - in the report, and in the identity each baseline is stored under (.claude/rules/moddability.md,
    // *Stable, namespaced identity*).
    private static string AcceptanceNameOfACallersScene(BenchmarkScenario scene) =>
        $"{Name}:{scene.Name.Replace(':', '-')}";

    // The scene as the acceptance measures it: its own tick, warm-up and reporting, the acceptance's window,
    // a budget that is the stricter of the scene's own and the epic's frame, and the heaviest simulation
    // turning beside it. The heaviest-world scene plays one of its own through the host, so it is measured
    // without a second beside it: two of them would halve the cores the one the frames draw from has.
    private BenchmarkScenario AtTheAcceptancesShape(BenchmarkScenario scene, string acceptanceName)
    {
        var itsOwnWorld = string.Equals(
            scene.Name, PresentationSuite.HeaviestWorldName, StringComparison.Ordinal);

        // The nightly window flat, whether the scene's own is longer or shorter: it is the window of the pass
        // and the identity its baseline is stored under says so (NightlyFrames). The owner's own pass never
        // measures a scene over less than the scene asks for.
        var measuredFrames = nightly
            ? NightlyFrames
            : MeasuredFrames > scene.MeasuredTicks ? MeasuredFrames : scene.MeasuredTicks;
        return scene.MeasuredAs(
            acceptanceName,
            measuredFrames,
            new TickBudget(
                scene.Budget.Median,
                Min(scene.Budget.Percentile99, AcceptancePercentile99),
                Min(scene.Budget.Maximum, AcceptanceMaximum)),

            // Whatever either suite's latest pass left behind goes before this one starts: a scene owns a
            // window and a graphics device, and SDL allows one of those in a process at a time. Both suites
            // are released and not only the other, because the scene's own start releases its suite's pass
            // too and doing it twice costs a pass that has not run nothing.
            () =>
            {
                _presentation.ReleaseTheLatestPass();
                _engine.DisposeEveryRenderScene();
                TurnTheHeaviestWorldBeside(!itsOwnWorld);
            },

            // The simulation beside the scene is part of what the scene was measured under, so it is
            // reported inside the scene's own object and its own troubles fail the scene: frames measured
            // beside a world that stopped turning are not frames measured under the acceptance's load. The
            // heaviest-world scene turns one of its own and says so itself.
            itsOwnWorld ? null : () => TheSceneAndTheWorldBesideIt(scene.LastTickJson),
            itsOwnWorld ? null : () => TheScenesFaultsAndTheWorldsBesideIt(scene.Faults),
            MeasuredUnderTheAcceptance(scene, measuredFrames, itsOwnWorld),

            // The one place this goal's regression rule is switched on: a row of this suite is read against
            // the baseline the owner's PC stored for it, and a median a tenth over or a 99th percentile a
            // quarter over fails the run (goal.md, *Owner-PC baselines*). Every other suite's rows keep the
            // stored baseline as information (ScenarioJudgement). A scene too light to be read that way is
            // held to its budget and its bytes alone, except on a nightly pass, which judges every row
            // against its runner's own history (work/m4-frame-bench/questions.md, Q17).
            judgedAgainstItsBaseline: nightly || !scene.TimesTooSmallToJudgeAgainstABaseline);
    }

    // The shape an acceptance row's baseline is stored under: whatever the scene itself says it was measured
    // under, and beside it this suite's own window and the load it ran under. A scene that declares nothing
    // of its own - the rendering suite's two, whose baselines were recorded before shapes existed - leaves
    // the acceptance's own facts as the whole line, which is still a shape no other identity shares
    // (progress.md, T8).
    private static Func<string> MeasuredUnderTheAcceptance(
        BenchmarkScenario scene, int measuredFrames, bool itsOwnWorld)
    {
        var itsOwn = scene.MeasuredUnder;
        var beside = itsOwnWorld ? "playing its own heaviest world" : "beside the heaviest world";
        var acceptance = FormattableString.Invariant($"{measuredFrames} measured frames, {beside}");
        return () => itsOwn?.Invoke() is { } declared ? $"{declared}, {acceptance}" : acceptance;
    }

    /// <summary>
    /// Turns the heaviest world beside the scenes, or stops the one turning: every measured scene but the
    /// one that plays its own is measured beside it, so it is started before the first scene that needs it
    /// and stopped before the one that does not, and no pass is measured beside two of them. Each scene's
    /// own start asks for what it needs (<see cref="AtTheAcceptancesShape"/>).
    /// </summary>
    internal void TurnTheHeaviestWorldBeside(bool wanted)
    {
        if (!wanted)
        {
            _beside?.Dispose();
            _beside = null;
            return;
        }

        // Kept across the scenes that want it: building it fills a full-size world, which is a scene's worth
        // of seconds and no part of what the next scene is measured under.
        _beside ??= new HeaviestSimulation(TimeProvider.System);
    }

    // The scene's own object with the world beside it spliced in as its first field. A scene reports one
    // JSON object, and the acceptance has something to add to it that the scene itself knows nothing of; a
    // scene that reports nothing is left reporting nothing.
    private string TheSceneAndTheWorldBesideIt(Func<string>? sceneJson)
    {
        var scene = sceneJson?.Invoke() ?? "null";
        return _beside is { } world && scene.Length > 2 && scene[0] == '{'
            ? $"{{\"heaviestSimulationBeside\":{world.Json()},{scene[1..]}"
            : scene;
    }

    private List<string> TheScenesFaultsAndTheWorldsBesideIt(Func<IReadOnlyList<string>>? sceneFaults)
    {
        var faults = new List<string>(sceneFaults?.Invoke() ?? []);
        faults.AddRange(_beside?.Faults() ?? []);
        return faults;
    }

    private static TimeSpan Min(TimeSpan scene, TimeSpan acceptance) =>
        scene < acceptance ? scene : acceptance;
}
