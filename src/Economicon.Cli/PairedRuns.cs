// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What two builds measured, run alternately: one pass of each build a pair, and which of them goes first
/// drawn from <see cref="Seed"/> afresh in every pair. Alternating is what makes background load fall on both
/// builds alike (goal.md, *Why*), and the coin flip is what stops the second slot going to the same build
/// every time - on a quiet PC the run that goes second is the slower one in 10 of 12 pairs, worth 0.35 %, a
/// third of the whole noise floor (work/bench-ab/progress.md, T1, finding 3).
/// </summary>
/// <param name="Seed">The seed each pair's order was drawn from.</param>
/// <param name="RanFirst">Which build went first in each pair, in the order the pairs ran.</param>
/// <param name="Scenarios">The scenarios both builds measured, which are the ones that can be compared.</param>
/// <param name="OnlyOneBuildMeasured">
/// The scenarios only one of the builds has (<see cref="ScenarioOfOneBuild"/>), ordered by name as
/// <paramref name="Scenarios"/> is.
/// </param>
public sealed record PairedRuns(
    int Seed,
    IReadOnlyList<ComparedBuild> RanFirst,
    IReadOnlyList<ScenarioPairs> Scenarios,
    IReadOnlyList<ScenarioOfOneBuild> OnlyOneBuildMeasured)
{
    /// <summary>
    /// The pairs a comparison runs unless it is told otherwise: above goal.md's floor of ten pairs, at 96.1 %
    /// coverage for the interval rather than ten pairs' 97.9 % with wider ends, and 24 runs of
    /// <c>diag-load</c> is 25 s of measurement, well inside goal.md's five minutes
    /// (work/bench-ab/progress.md, T1).
    /// </summary>
    public const int DefaultPairs = 12;

    /// <summary>How many pairs ran, which is one run of each build each.</summary>
    public int Pairs => RanFirst.Count;

    /// <summary>
    /// Runs <paramref name="pairs"/> pairs, each pair one pass of each build in an order drawn from
    /// <paramref name="seed"/>. A pass answers with what it measured for every scenario it measured, under
    /// the scenario's <c>pack:name</c> (<see cref="BenchPass.Measure"/>).
    /// </summary>
    public static PairedRuns Of(
        Func<IReadOnlyDictionary<string, ScenarioMeasurement>> runTheBase,
        Func<IReadOnlyDictionary<string, ScenarioMeasurement>> runTheHead,
        int pairs,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(runTheBase);
        ArgumentNullException.ThrowIfNull(runTheHead);

        // The bounds are the comparison's, checked here so a run that could never be judged is refused before
        // it measures for minutes rather than after.
        if (pairs < PairedComparison.LeastPairs || pairs > PairedComparison.MostPairs)
        {
            throw new ArgumentException(
                $"A comparison runs between {PairedComparison.LeastPairs} and {PairedComparison.MostPairs} "
                + $"pairs, and was asked for {pairs}.",
                nameof(pairs));
        }

        // Economicon.Cli is not a simulation assembly, so a seeded System.Random is allowed here. The seed
        // is reported, which is the comparison's record of how its pairs were ordered.
        var draw = new Random(seed);
        var ranFirst = new ComparedBuild[pairs];
        var basePasses = new IReadOnlyDictionary<string, ScenarioMeasurement>[pairs];
        var headPasses = new IReadOnlyDictionary<string, ScenarioMeasurement>[pairs];
        for (var pair = 0; pair < pairs; pair++)
        {
            // One coin flip a pair, not a shuffle of all the runs: the two builds still alternate inside the
            // pair, which is what pairs them against the same stretch of background load.
            ranFirst[pair] = draw.Next(2) == 0 ? ComparedBuild.Base : ComparedBuild.Head;
            if (ranFirst[pair] == ComparedBuild.Base)
            {
                basePasses[pair] = PassOf(runTheBase, ComparedBuild.Base, pair, pairs);
                headPasses[pair] = PassOf(runTheHead, ComparedBuild.Head, pair, pairs);
            }
            else
            {
                headPasses[pair] = PassOf(runTheHead, ComparedBuild.Head, pair, pairs);
                basePasses[pair] = PassOf(runTheBase, ComparedBuild.Base, pair, pairs);
            }
        }

        var (compared, onlyOneBuild) = OfEachScenario(basePasses, headPasses);
        return new PairedRuns(seed, ranFirst, compared, onlyOneBuild);
    }

    private static IReadOnlyDictionary<string, ScenarioMeasurement> PassOf(
        Func<IReadOnlyDictionary<string, ScenarioMeasurement>> run, ComparedBuild build, int pair, int pairs)
    {
        try
        {
            return run();
        }
        catch (Exception threw)
        {
            // A pass is another build's own process and the reading of what it printed, so it can fail in as
            // many ways as the operating system has: this is that boundary, and nothing is swallowed - what it
            // threw is named, said and carried whole, with the build and the pair it happened in.
            throw new InvalidOperationException(
                $"The {Named(build)} build's pass in pair {WhichPair(pair, pairs)} threw {threw.GetType().Name}: "
                + $"'{threw.Message}'. The comparison stopped there.",
                threw);
        }
    }

    /// <summary>
    /// Every scenario any pass measured, sorted into the ones both builds measured - each one's pairs in the
    /// order the pairs ran - and the ones only one build has.
    /// </summary>
    /// <remarks>
    /// The scenarios are those of all the passes together, so a scenario is never quietly dropped from the
    /// comparison. They are ordered by name, which is an order a report can rely on whatever a pass's own
    /// dictionary enumerates in.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// A pass measured nothing for a scenario its build's other passes measured, or the two builds have no
    /// scenario in common.
    /// </exception>
    private static (List<ScenarioPairs> Compared, List<ScenarioOfOneBuild> OnlyOneBuild) OfEachScenario(
        IReadOnlyDictionary<string, ScenarioMeasurement>[] basePasses,
        IReadOnlyDictionary<string, ScenarioMeasurement>[] headPasses)
    {
        var measured = EveryScenarioMeasured(basePasses, headPasses);
        var compared = new List<ScenarioPairs>(measured.Count);
        var onlyOneBuild = new List<ScenarioOfOneBuild>();
        foreach (var scenario in measured)
        {
            var ofTheBase = RunsOf(basePasses, scenario, ComparedBuild.Base);
            var ofTheHead = RunsOf(headPasses, scenario, ComparedBuild.Head);
            if (ofTheBase is null || ofTheHead is null)
            {
                // One of the two is there: the scenario came from the union of what the passes measured.
                onlyOneBuild.Add(ofTheBase is null
                    ? new ScenarioOfOneBuild(scenario, ComparedBuild.Head, ofTheHead!)
                    : new ScenarioOfOneBuild(scenario, ComparedBuild.Base, ofTheBase));
                continue;
            }

            var pairs = new MeasuredPair[basePasses.Length];
            for (var pair = 0; pair < pairs.Length; pair++)
            {
                pairs[pair] = new MeasuredPair(
                    ofTheBase[pair].MedianNanoseconds, ofTheHead[pair].MedianNanoseconds);
            }

            compared.Add(new ScenarioPairs(scenario, pairs, ofTheHead));
        }

        if (compared.Count == 0)
        {
            // A comparison that compared nothing may not answer "no slowdown": the two suites have moved
            // apart far enough that nothing of this build was judged at all.
            var apart = onlyOneBuild.Select(only => $"'{only.Scenario}' ({Named(only.MeasuredBy)})");
            throw new InvalidOperationException(
                $"No scenario was measured by both builds over {basePasses.Length} pairs, so there is "
                + $"nothing to compare: {string.Join(", ", apart)}.");
        }

        return (compared, onlyOneBuild);
    }

    // The names of all the passes of both builds together, in one order a report can rely on.
    private static SortedSet<string> EveryScenarioMeasured(
        IReadOnlyDictionary<string, ScenarioMeasurement>[] basePasses,
        IReadOnlyDictionary<string, ScenarioMeasurement>[] headPasses)
    {
        var measured = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var pass in basePasses)
        {
            measured.UnionWith(pass.Keys);
        }

        foreach (var pass in headPasses)
        {
            measured.UnionWith(pass.Keys);
        }

        if (measured.Count == 0)
        {
            throw new InvalidOperationException(
                $"Neither build measured a single scenario over {basePasses.Length} pairs. There is nothing "
                + "to compare.");
        }

        return measured;
    }

    /// <summary>
    /// One build's runs of one scenario, one a pair: all of them, or none at all when that build does not
    /// have the scenario.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Some of that build's passes measured the scenario and others did not, which is a pass that went wrong
    /// and not a scenario the build does not have.
    /// </exception>
    private static ScenarioMeasurement[]? RunsOf(
        IReadOnlyDictionary<string, ScenarioMeasurement>[] passes, string scenario, ComparedBuild build)
    {
        var runs = new ScenarioMeasurement[passes.Length];
        var measured = 0;
        var firstWithout = -1;
        for (var pass = 0; pass < passes.Length; pass++)
        {
            if (passes[pass].TryGetValue(scenario, out var measurement))
            {
                runs[pass] = measurement;
                measured++;
            }
            else if (firstWithout < 0)
            {
                firstWithout = pass;
            }
        }

        if (measured == passes.Length)
        {
            return runs;
        }

        return measured == 0
            ? null
            : throw new InvalidOperationException(
                $"The {Named(build)} build's pass in pair {WhichPair(firstWithout, passes.Length)} measured "
                + $"nothing for '{scenario}', which {measured} of its own passes measured. The comparison "
                + "stopped there.");
    }

    // Pairs are counted from one in anything a reader sees, and the total is said with it: a comparison is a
    // run of minutes, so which pair of how many is what tells a reader how far it had got.
    private static string WhichPair(int pair, int pairs) => $"{pair + 1} of {pairs}";

    // The words --against's own report calls the two builds by (goal.md).
    private static string Named(ComparedBuild build) => build == ComparedBuild.Base ? "base" : "head";
}
