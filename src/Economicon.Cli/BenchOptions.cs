// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// What one command line of <c>bench</c> asked for, read from the words after the verb, and beside it how
/// this run starts a child to measure one scenario in (<see cref="ChildLaunch"/>), which is not asked for on
/// a command line but is what the run measures with.
/// </summary>
internal readonly record struct BenchOptions(
    string Suite,
    string BaselineFilePath,
    bool TheDefaultBaselineFile,
    bool Json,
    bool Record,
    string? Against,
    string? Pictures,
    int FramesInFlight,
    bool TraceFences)
{
    /// <summary>The file the baselines are read from when <c>--baselines</c> names none.</summary>
    internal static readonly string DefaultBaselineFile = Path.Combine("benchmarks", "baselines.jsonl");

    /// <summary>
    /// What the options after the suite asked for, or none when one of them is not an option of this verb.
    /// </summary>
    internal static BenchOptions? Of(string suite, string[] afterTheSuite)
    {
        var options = new BenchOptions(
            suite, DefaultBaselineFile, true, false, false, null, null, PresentationSuite.HostFramesInFlight, false);
        var rest = afterTheSuite.AsSpan();
        while (rest.Length > 0)
        {
            if (ReadOption(rest, options) is not { } next)
            {
                return null;
            }

            options = next;
            rest = rest[(rest[0] is "--json" or "--record" or "--trace-fences" or "--nightly"
                or "--visible-window" or "--for-a-suite-run" ? 1 : 2)..];
        }

        return options;
    }

    internal string[] Only { get; init; } = [];

    /// <summary>
    /// What the scenarios this run's own limits name measured earlier in the pass this run is part of
    /// (<see cref="MeasuredEarlier"/>). None for a run that measures its whole suite, which measures those
    /// scenarios itself; a child measures one scenario, so the run that started it hands over what the
    /// scenario its limit names measured.
    /// </summary>
    internal IReadOnlyList<MeasuredEarlier> MeasuredEarlierInThePass { get; init; } = [];

    /// <summary>
    /// How a child that measures one scenario of this suite is started, or none when this run measures every
    /// scenario in the process it was started in: a build with no assembly to point a <c>dotnet</c> at, or a
    /// suite whose scenarios were handed in by code and which no child would know the names of
    /// (<see cref="EconLaunch"/>, goal.md, <c>Done when</c>, item 2).
    /// </summary>
    internal EconLaunch? ChildLaunch { get; init; }

    /// <summary>
    /// Whether a parent asked this run to measure the whole suite in the process it was started in, however
    /// many scenarios the suite holds (<see cref="BenchInOneProcess"/>). It is the one thing that stores and
    /// looks a pass's rows up under <c>beside the rest of its suite</c>: a run that shares one process
    /// because the engine could never have isolated its scenarios - handed in by code, or a build with no
    /// assembly beside it - was asked for nothing and keeps the plain identity its rows were recorded under
    /// (work/speed-test-isolation/progress.md, T11).
    /// </summary>
    internal bool AskedForOneProcess { get; init; }

    /// <summary>
    /// Whether this run measures one scenario on behalf of a run of the whole suite, which has already
    /// checked whatever that suite requires of a complete pass (<c>--for-a-suite-run</c>). Only a suite that
    /// requires more of a pass than the scenarios it was asked for reads it: <c>presentation-acceptance</c>
    /// refuses a line that would leave a drawn scene out, and a child measuring one scene for a parent that
    /// is measuring all of them is not such a line (<see cref="PresentationAcceptance.ScenesItWouldMiss"/>).
    /// </summary>
    internal bool ForASuiteRun { get; init; }

    /// <summary>
    /// What a completed frame must pass for its CPU zones to be kept, where the run names one: how a hitch
    /// capture is demonstrated on a machine whose frames all keep their budget. None leaves each scenario's
    /// own maximum budget as the line, which is where a hitch is counted either way.
    /// </summary>
    internal int? HitchOverMicroseconds { get; init; }

    /// <summary>
    /// Whether the run is measured and judged by the nightly policy (<c>--nightly</c>): a drawn scene timed
    /// on the CPU frame rather than on the intervals between its completions, its GPU-inclusive frames
    /// reported beside and judged by nothing, the scenario's absolute time budgets reported and not judged,
    /// and every row read against this runner's own baseline by the looser nightly shares, which only notes
    /// what it finds (<see cref="ScenarioJudgement.Notes"/>). Beside <c>--against</c> a slowdown is a note
    /// too (<see cref="ScenarioComparison.ASlowdownIsANote"/>). The policy a hosted runner on a software driver is measured under
    /// (work/m4-frame-bench/goal.md, "Nightly CI runs every presentation scene with a separate timing
    /// policy").
    /// </summary>
    internal bool Nightly { get; init; }

    /// <summary>
    /// Whether a scene that asks for it draws into a visible window (<c>--visible-window</c>). Off by
    /// default, because a scene that draws runs offscreen; the report flow's own acceptance asks for the
    /// visible window on the command line (<c>PresentationSuite.VisibleWindow</c>).
    /// </summary>
    internal bool VisibleWindow { get; init; }

    /// <summary>
    /// The options of this run a child measuring one of its scenarios is given, between the suite and
    /// <c>--only</c>: everything that changes what a pass measures, how it is judged or where it writes, so a
    /// scenario measured in a child is measured under the line the run was started with. <c>--json</c> is how
    /// the parent reads the child and <c>--only</c> names the scenario, both added where the child is made
    /// (<see cref="ScenarioPass"/>); <c>--against</c> never reaches a child, because a comparison measures in
    /// builds of its own (<see cref="BenchComparison"/>).
    /// </summary>
    /// <param name="recording">
    /// Whether this child is to record its scenario's baseline. The run's own <c>--record</c> is not enough:
    /// a suite where some scenarios already have a baseline records only the rest, and a child asked to
    /// record a scenario that has one would refuse the whole line (<c>BenchCommand.MeasureOnTheHost</c>).
    /// </param>
    /// <param name="measuredEarlier">
    /// What the scenarios the one this child measures limits itself against measured earlier in this pass,
    /// which the child cannot measure itself (<see cref="MeasuredEarlier"/>). Empty for a scenario that
    /// limits itself against none, and for one whose limit names a scenario this pass has not run.
    /// </param>
    internal IReadOnlyList<string> WhatAChildIsGiven(
        bool recording, IReadOnlyList<MeasuredEarlier> measuredEarlier)
    {
        ArgumentNullException.ThrowIfNull(measuredEarlier);

        // The path the parent resolved, never the child's own default: the default is read under the folder
        // econ was run in, and a child must read and write the one file the parent reported.
        // First, because it says what this run is: one scenario measured for a run of the whole suite.
        var given = new List<string> { "--for-a-suite-run", "--baselines", BaselineFilePath };
        if (recording)
        {
            given.Add("--record");
        }

        if (Pictures is { } folder)
        {
            given.AddRange(["--pictures", folder]);
        }

        if (HitchOverMicroseconds is { } over)
        {
            given.AddRange(["--hitch-over", over.ToString(CultureInfo.InvariantCulture)]);
        }

        if (Nightly)
        {
            given.Add("--nightly");
        }

        AddTheDrawnShape(given);

        // Last of the run's own options and before --only: what the scenario this child is about to measure
        // reads its limits against, which the child cannot measure itself (T5).
        foreach (var earlier in measuredEarlier)
        {
            given.AddRange([MeasuredEarlier.Option, earlier.Word]);
        }

        return given;
    }

    // What the drawn suites are shaped by. Left off where the run asked for none of it, so a child's command
    // line holds what was asked for and not what it would have defaulted to anyway.
    private void AddTheDrawnShape(List<string> given)
    {
        if (VisibleWindow)
        {
            given.Add("--visible-window");
        }

        if (FramesInFlight != PresentationSuite.HostFramesInFlight)
        {
            given.AddRange(["--frames-in-flight", FramesInFlight.ToString(CultureInfo.InvariantCulture)]);
        }

        if (TraceFences)
        {
            given.Add("--trace-fences");
        }
    }

    // A word starting with '-' is a missing value, so another option cannot become a scenario name.
    private static BenchOptions? ReadOption(ReadOnlySpan<string> rest, BenchOptions options) => rest switch
    {
        ["--json", ..] => options with { Json = true },
        ["--record", ..] => options with { Record = true },
        ["--trace-fences", ..] => options with { TraceFences = true },
        ["--visible-window", ..] => options with { VisibleWindow = true },
        ["--nightly", ..] => options with { Nightly = true },
        ["--for-a-suite-run", ..] => options with { ForASuiteRun = true },
        ["--frames-in-flight", var depth, ..] when int.TryParse(depth, CultureInfo.InvariantCulture, out var frames)
            && frames is >= RendererSettings.FewestFramesInFlight and <= RendererSettings.MostFramesInFlight =>
            options with { FramesInFlight = frames },
        ["--hitch-over", var microseconds, ..] when int.TryParse(
            microseconds, CultureInfo.InvariantCulture, out var over) && over > 0 =>
            options with { HitchOverMicroseconds = over },
        ["--baselines", var file, ..] => options with { BaselineFilePath = file, TheDefaultBaselineFile = false },
        ["--pictures", var folder, ..] when !folder.StartsWith('-') => options with { Pictures = folder },
        ["--against", var commitish, ..] when !commitish.StartsWith('-') => options with { Against = commitish },
        ["--only", var scenario, ..] when !scenario.StartsWith('-') =>
            options with { Only = [.. options.Only, scenario] },
        [MeasuredEarlier.Option, var word, ..] when MeasuredEarlier.Of(word) is { } earlier =>
            options with { MeasuredEarlierInThePass = [.. options.MeasuredEarlierInThePass, earlier] },
        _ => null,
    };
}
