// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>What one command line of <c>bench</c> asked for, read from the words after the verb.</summary>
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
            rest = rest[(
                rest[0] is "--json" or "--record" or "--trace-fences" or "--nightly" or "--visible-window"
                    ? 1
                    : 2)..];
        }

        return options;
    }

    internal string[] Only { get; init; } = [];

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
    /// and every row read against this runner's own baseline by the looser nightly shares
    /// (<see cref="ScenarioJudgement"/>). The policy a hosted runner on a software driver is measured under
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

    // A word starting with '-' is a missing value, so another option cannot become a scenario name.
    private static BenchOptions? ReadOption(ReadOnlySpan<string> rest, BenchOptions options) => rest switch
    {
        ["--json", ..] => options with { Json = true },
        ["--record", ..] => options with { Record = true },
        ["--trace-fences", ..] => options with { TraceFences = true },
        ["--visible-window", ..] => options with { VisibleWindow = true },
        ["--nightly", ..] => options with { Nightly = true },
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
        _ => null,
    };
}
