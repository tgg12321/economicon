// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What two builds measured, run alternately: one pass of each build a pair, and which of them goes first
/// drawn from <see cref="Seed"/> afresh in every pair. Alternating is what makes background load fall on both
/// builds alike (goal.md, *Why*), and the coin flip is what stops the second slot going to the same build
/// every time - on a quiet PC the run that goes second is the slower one in 10 of 12 pairs, worth 0.35 %, a
/// third of the whole noise floor (work/bench-ab/progress.md, T1, finding 3).
/// </summary>
public sealed record PairedRuns(
    int Seed, IReadOnlyList<ComparedBuild> RanFirst, IReadOnlyList<ScenarioPairs> Scenarios)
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

        return new PairedRuns(seed, ranFirst, PairsOfEachScenario(basePasses, headPasses));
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
    /// The pairs of every scenario any pass measured, each scenario's pairs in the order the pairs ran.
    /// </summary>
    /// <remarks>
    /// The scenarios are those of all the passes together, so a pass that is missing one another pass
    /// measured is an error rather than a scenario quietly dropped from the comparison. They are ordered by
    /// name, which is an order a report can rely on whatever a pass's own dictionary enumerates in.
    /// </remarks>
    private static List<ScenarioPairs> PairsOfEachScenario(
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

        var scenarios = new List<ScenarioPairs>(measured.Count);
        foreach (var scenario in measured)
        {
            var pairs = new MeasuredPair[basePasses.Length];
            var headRuns = new ScenarioMeasurement[basePasses.Length];
            for (var pair = 0; pair < pairs.Length; pair++)
            {
                var ofTheBase = MeasurementOf(basePasses[pair], scenario, ComparedBuild.Base, pair, pairs.Length);
                headRuns[pair] = MeasurementOf(headPasses[pair], scenario, ComparedBuild.Head, pair, pairs.Length);
                pairs[pair] = new MeasuredPair(
                    ofTheBase.MedianNanoseconds, headRuns[pair].MedianNanoseconds);
            }

            scenarios.Add(new ScenarioPairs(scenario, pairs, headRuns));
        }

        return scenarios;
    }

    private static ScenarioMeasurement MeasurementOf(
        IReadOnlyDictionary<string, ScenarioMeasurement> pass,
        string scenario,
        ComparedBuild build,
        int pair,
        int pairs) =>
        pass.TryGetValue(scenario, out var measurement)
            ? measurement
            : throw new InvalidOperationException(
                $"The {Named(build)} build's pass in pair {WhichPair(pair, pairs)} measured nothing for "
                + $"'{scenario}', which other passes of this comparison measured. The comparison stopped "
                + "there.");

    // Pairs are counted from one in anything a reader sees, and the total is said with it: a comparison is a
    // run of minutes, so which pair of how many is what tells a reader how far it had got.
    private static string WhichPair(int pair, int pairs) => $"{pair + 1} of {pairs}";

    // The words --against's own report calls the two builds by (goal.md).
    private static string Named(ComparedBuild build) => build == ComparedBuild.Base ? "base" : "head";
}
