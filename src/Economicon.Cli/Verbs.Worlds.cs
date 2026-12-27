// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The verbs that run a world or talk to one that is running: a scenario, the diagnostics workload, a
/// benchmark suite, a sweep of seeds, and the server a running world answers through. One of the three
/// groups <see cref="Verbs.All"/> is assembled from.
/// </summary>
internal static partial class Verbs
{
    private static IReadOnlyList<CommandVerb> TheVerbsThatRunAWorld { get; } =
    [
        new(
            "bench",
            "Measures one suite of benchmark scenarios, judges each against the baseline stored for this "
                + "machine, and reports the numbers.",
            "<suite>",
            [
                VerbOption.Alone("--json", "Print the report as JSON instead of as text."),
                VerbOption.Alone("--record", "Write this pass's numbers as the stored baseline for this machine."),
                new("--baselines", "file", "Read and write the baselines in this file instead of the default one."),
                new("--against", "commit", "Build that commit and judge this build against it over pairs of runs."),
                new("--pictures", "folder", "Write the pictures each scenario draws of its pass into this folder."),
                new("--only", "scenario", "Run only this full scenario name; repeat to select several scenarios."),
                new(
                    "--hitch-over",
                    "microseconds",
                    "Keep the CPU zones of every frame longer than this instead of every frame over the "
                        + "scenario's own maximum. The hitches reported stay the scenario's own."),
                VerbOption.Alone(
                    "--for-a-suite-run",
                    "This run measures the one scenario --only names on behalf of a run of the whole suite, "
                        + "which has already been held to whatever that suite requires of a complete pass. "
                        + "econ bench gives it to every child it starts to measure a scenario in a process of "
                        + "its own."),
                new(
                    "--measured-earlier",
                    "scenario=median,99th,maximum",
                    "Read this run's limits on another scenario against those three times in nanoseconds, "
                        + "rather than against a pass of that scenario in this run. econ bench gives it to a "
                        + "child whose scenario limits itself against one the run measured earlier."),
                VerbOption.Alone(
                    "--nightly",
                    "For a machine with no GPU of its own: time a drawn scene by its CPU frame less the wait "
                        + "for a frame in flight, report its GPU-inclusive frames unjudged beside that, leave "
                        + "each scenario's own time budgets unjudged, and fail every row beyond the looser "
                        + "nightly share of this machine's own baseline."),
                VerbOption.Alone(
                    "--visible-window",
                    "Draw the scenes that take a window into one the owner can see, instead of the hidden "
                        + "one every scene draws into by default. Only presentation:moment-report takes it, "
                        + "and the window is part of the shape its baseline is stored under, so a visible "
                        + "pass and a hidden one are never compared."),
            ],
            [
                VerbExit.Ok("every scenario stayed within its budget and allocated nothing per tick"),
                new(ExitCode.ScenarioFailed, "a scenario was over its budget or allocated while it ran"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError("a scenario or the build it was judged against could not be run"),
            ],
            (options, host) => host.Machine is { } machine
                // Scenarios handed in by code until the mod loader exists (VerbHost.BenchScenarios): no econ
                // declares them, so no child could be asked for one and every one of them is measured here.
                // Nothing asked for that, so such a pass keeps the plain identity its rows are stored under
                // (BenchCommand.BesideTheRestOf).
                ? BenchCommand.Run(
                    options, host.Output, host.Error, host.Time, machine, host.BenchScenarios,
                    childLaunch: null, askedForOneProcess: false)
                : BenchSuites.Bench(
                    options,
                    host.Output,
                    host.Error,
                    host.Time,
                    BenchmarkHost.OfThisProcess,
                    host.BenchScenarios)),
        new(
            "call",
            "Asks the world an econ serve is holding to do one thing and prints the JSON it answered. With "
                + "no method named, lists every method a served world answers and what each of them takes.",
            "[<method> [--<argument> <value>]...]",
            [
                VerbOption.Alone("--json", "Print the list of methods as JSON instead of as text."),
                new("--run", "folder", "The run folder of the world to call, instead of the newest one being served."),
                new("--runs", "folder", "Where run folders are looked for, 'runs' by default."),
            ],
            [
                VerbExit.Ok("the world answered the request"),
                VerbExit.UsageError($"{TheCommandLineWasWrong}, or a method no served world answers"),
                VerbExit.EngineError(
                    "no world is being served out of that run folder, or the world answered that the "
                        + "request failed; the answer says which"),
            ],
            (options, host) => CallCommand.Run(options, host.Output, host.Error)),
        new(
            "diag",
            "Runs the engine's fixed diagnostics workload and leaves a run folder holding its log, its "
                + "metrics and its trace.",
            Takes: null,
            [
                VerbOption.Alone("--json", "Print the run's ID and files as JSON instead of as text."),
                new(
                    "--reports",
                    "folder",
                    "Where a crash report goes if the run fails with an error nothing here answers. Without "
                        + "it the run keeps no crash guard and such a failure ends the process as before."),
                new("--runs", "folder", "Where the run folder is made, 'runs' by default."),
                new("--threads", "count", "How many threads the systems may split their work across."),
            ],
            [
                VerbExit.Ok("the workload ran and its files were written"),
                VerbExit.UsageError(TheCommandLineWasWrong),
            ],
            (options, host) => DiagCommand.Run(options, host.Output, host.Error, host.Time, host.Mods)),
        new(
            "run",
            "Runs one scenario file and leaves a run folder holding its report, its log and the trace it was "
                + "asked for, or plays it as the peers of one game and compares their state as it goes.",
            "<scenario>",
            [
                VerbOption.Alone(
                    "--crash",
                    "Fail on purpose once the world stands, so that the run leaves a crash report in "
                        + "crash-reports beside the run folders and exits as an engine error."),
                new(
                    "--from",
                    "index",
                    "Which watch change the printed page of them starts at, or which missing pack and name "
                        + "the page of a refused load starts at."),
                VerbOption.Alone(
                    "--hitches",
                    "Record every tick over the scenario's hitch budget with its zones, as a run does by default."),
                VerbOption.Alone("--json", "Print a bounded summary of the run as JSON instead of as text."),
                new(
                    "--load",
                    "save",
                    "Restore this save into the world the scenario's packs build, before its first tick. A "
                        + "save whose state needs content not loaded here loads nothing and says what it needs."),
                VerbOption.Alone("--no-hitches", "Record no tick that goes over the scenario's hitch budget."),
                new(
                    "--peers",
                    "count",
                    "Play the scenario as this many peers of one game in this process, 2 to 8, comparing "
                        + "their state at every checkpoint instead of writing a run folder."),
                new(
                    "--reports",
                    "folder",
                    "Where a crash report goes if the run fails with an error nothing here answers. Without "
                        + "it the run keeps no crash guard and such a failure ends the process as before."),
                new("--runs", "folder", "Where the run folder is made, 'runs' by default."),
                new(
                    "--save",
                    "file",
                    "Write the world the run ends with to this file as a save, with the content it was "
                        + "built over recorded in it."),
                VerbOption.Alone(
                    "--snapshot",
                    "Keep the world the run ends with as world.snapshot, for econ inspect to answer on."),
                new("--threads", "count", "How many threads the systems may split their work across."),
                VerbOption.Alone("--trace", "Write trace.json as well, holding every zone of every tick."),
                new(
                    "--watch",
                    "query",
                    "Log every change a system makes to this state, once per query watched."),
            ],
            [
                VerbExit.Ok("every claim held, the world kept every rule, and every peer of a peered run agreed"),
                new(
                    ExitCode.ScenarioFailed,
                    "a claim did not hold, the world broke a rule, or peers did not share a store's state at a checkpoint"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "a system or an invariant threw, a peered run's start was refused because its peers "
                        + "would not simulate the same game, or a save given to --load was refused because "
                        + "its state refers to content not loaded here, which lists every missing pack and "
                        + "name with how many references the state holds to each; the answer says where. An "
                        + "error nothing here answers leaves a crash report and this code as well"),
            ],
            (options, host) => RunCommand.Run(options, host.Output, host.Error, host.Time, host.Catalog)),
        new(
            "serve",
            "Hosts one scenario file's world for control clients instead of running its ticks: it waits at "
                + "tick 0 until one of them steps it, and leaves the run folder a run leaves when one of "
                + "them stops it.",
            "<scenario>",
            [
                VerbOption.Alone(
                    "--crash",
                    "Fail on purpose once the world stands, so that the run leaves a crash report in "
                        + "crash-reports beside the run folders and exits as an engine error."),
                VerbOption.Alone(
                    "--hitches",
                    "Record every tick over the scenario's hitch budget with its zones, as a serve does by default."),
                VerbOption.Alone(
                    "--json",
                    "Print a bounded summary of the run as JSON when the serve ends, instead of as text."),
                VerbOption.Alone("--no-hitches", "Record no tick that goes over the scenario's hitch budget."),
                new(
                    "--reports",
                    "folder",
                    "Where a crash report goes if the run fails with an error nothing here answers. Without "
                        + "it the run keeps no crash guard and such a failure ends the process as before."),
                new("--runs", "folder", "Where the run folder is made, 'runs' by default."),
                new("--threads", "count", "How many threads the systems may split their work across."),
                VerbOption.Alone("--trace", "Write trace.json as well, holding every zone of every tick."),
            ],
            [
                VerbExit.Ok("a client stopped the serve and every claim the scenario made held"),
                new(ExitCode.ScenarioFailed, "a claim the scenario made did not hold"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "a system threw while the world ticked, or the serve stopped listening before a client "
                        + "stopped it; the report says where. An error nothing here answers leaves a crash "
                        + "report and this code as well"),
            ],
            (options, host) => ServeCommand.Run(
                options, host.Output, host.Error, host.Time, host.Catalog, host.Presentation, host.Screen)),
        new(
            "sweep",
            "Runs one scenario file once per seed of a range, every world in this process on one worker "
                + "pool, and leaves a run folder holding each world's report and one over all of them.",
            "<scenario> --seeds a..b",
            [
                VerbOption.Alone(
                    "--crash",
                    "Fail on purpose once the world stands, so that the run leaves a crash report in "
                        + "crash-reports beside the run folders and exits as an engine error."),
                VerbOption.Alone(
                    "--hitches",
                    "Record every tick over the scenario's hitch budget with its zones, as a sweep does by default."),
                VerbOption.Alone("--json", "Print a bounded summary of the sweep as JSON instead of as text."),
                VerbOption.Alone("--no-hitches", "Record no tick that goes over the scenario's hitch budget."),
                new(
                    "--reports",
                    "folder",
                    "Where a crash report goes if the run fails with an error nothing here answers. Without "
                        + "it the run keeps no crash guard and such a failure ends the process as before."),
                new("--runs", "folder", "Where the run folder is made, 'runs' by default."),
                new("--seeds", "a..b", "The seeds to run a world for, both of them run. Required."),
                new("--skip", "n", "How many worlds to pass over before the page that is printed."),
                new("--threads", "count", "How many threads the systems may split their work across."),
                VerbOption.Alone("--trace", "Write each world's trace.json as well, holding every zone of every tick."),
            ],
            [
                VerbExit.Ok("every world held: every claim of every seed was true and every rule was kept"),
                new(
                    ExitCode.ScenarioFailed,
                    "a claim did not hold or a rule broke in at least one world; the report says which seeds"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "a system or an invariant threw while one of the worlds ticked; that world's report "
                        + "says where. An error nothing here answers leaves a crash report and this code as well"),
            ],
            (options, host) => SweepCommand.Run(options, host.Output, host.Error, host.Time, host.Catalog)),
    ];
}
