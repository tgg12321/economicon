// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// <c>econ bench &lt;suite&gt; --against &lt;commit&gt;</c>: the build of that commit and this build measured
/// alternately, pair by pair, in processes of their own, and judged on the median of the pairs' ratios. Both
/// builds then meet the same background load, which is what makes a slowdown judgeable on a PC that is
/// running games (goal.md, *Why*).
/// </summary>
/// <param name="Suite">The suite to measure, which both builds are asked for by name.</param>
/// <param name="Machine">The machine this is measured on, for the report to name.</param>
/// <param name="AllowedProcessors">
/// The processors both builds' runs were allowed to use, for the report to name
/// (<see cref="Cli.AllowedProcessors"/>). Each pass is a child of this process and inherits them.
/// </param>
/// <param name="TheBaseBuild">
/// The build to judge against, made or found when the comparison runs (<see cref="BaseBuildCache.Of"/>).
/// Making it is seconds of work on a commit that has not been built here, and nothing at all on one that
/// has.
/// </param>
/// <param name="HeadEcon">
/// The <c>econ.dll</c> of the build being judged: this one. A pass is another process, so this build cannot
/// measure itself in the process it is already in.
/// </param>
/// <param name="Scenarios">
/// The suite as this build declares it, which is where each scenario's own budget and the zero-byte rule
/// come from: those still hold in this mode, and only the parent knows them (goal.md, *Done when*, item 3).
/// </param>
/// <param name="Pairs">How many pairs to run (<see cref="PairedRuns.DefaultPairs"/>).</param>
/// <param name="Seed">The seed each pair's order is drawn from, which the report prints.</param>
/// <param name="PassTimeout">How long one pass of one build may take (<see cref="BenchPass"/>).</param>
public sealed record BenchComparison(
    string Suite,
    Machine Machine,
    string AllowedProcessors,
    Func<BaseBuild> TheBaseBuild,
    string HeadEcon,
    IReadOnlyList<BenchmarkScenario> Scenarios,
    int Pairs,
    int Seed,
    TimeSpan PassTimeout)
{
    /// <summary>
    /// What this mode judges against, as its report says it: the base build, and no stored baseline at all
    /// (work/bench-ab/questions.md, A2). Kept here, on the mode it is true of, and read from here by the
    /// test that pins it, so the sentence and its test cannot drift apart - as
    /// <c>BenchCommand.TheBaselineIsInformation</c> is for the plain mode's opposite sentence.
    /// </summary>
    public const string NoStoredBaselineIsRead =
        "no stored baseline is read in this mode: the base build is what this one is judged against";

    /// <summary>
    /// Where the base builds of this machine are kept: outside every checkout, so no gate walks them and
    /// every worktree of the repository shares what has been built (work/bench-ab/progress.md, T5).
    /// </summary>
    private static readonly string BaseBuilds = Path.Combine(Path.GetTempPath(), "economicon-base-builds");

    /// <summary>
    /// How long making a base build may take. A cold one measured 4.0 s on the owner's PC; five minutes is
    /// for a machine that has to restore its packages first, and still says "stuck" rather than "slow"
    /// (work/bench-ab/progress.md, T5).
    /// </summary>
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long one pass of one build may take. A pass of the <c>engine</c> suite measured about a second on
    /// the owner's PC (work/bench-ab/progress.md, T3); two minutes is a hundred times that, because a mod's
    /// suite is as long as the mod made it, and it is a stuck-detector and not a budget.
    /// </summary>
    private static readonly TimeSpan PassLimit = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The comparison <c>--against <paramref name="commitish"/></c> asks for: that commit built in a
    /// throwaway worktree and kept per commit, this build's own econ, and the pairs run in an order drawn
    /// afresh every time the verb is run.
    /// </summary>
    public static BenchComparison Against(
        string commitish, string suite, Machine machine, string allowedProcessors,
        IReadOnlyList<BenchmarkScenario> scenarios)
    {
        // The repository is the one econ was run in, which is the checkout whose history a commit-ish names.
        var cache = new BaseBuildCache(Directory.GetCurrentDirectory(), BaseBuilds, BuildTimeout);
        return new BenchComparison(
            suite,
            machine,
            allowedProcessors,
            () => cache.Of(commitish),
            EconOfThisBuild(),
            scenarios,
            PairedRuns.DefaultPairs,
            // Economicon.Cli is not a simulation assembly, so a random seed is allowed here. It is drawn
            // afresh every run, which is what makes the orders not fixed (goal.md, outcome 1), and printed,
            // which is the report's record of how the pairs were ordered.
            Random.Shared.Next(),
            PassLimit);
    }

    /// <summary>
    /// Runs the comparison and writes its report. <paramref name="json"/> makes standard output exactly one
    /// object and nothing else, as the verb's own <c>--json</c> does, so nothing of a run of minutes is
    /// printed there until the report is whole.
    /// </summary>
    /// <returns>Design section 9's codes: 0 every scenario clear of the tolerance, 1 one of them not, 2 a
    /// commit-ish the repository does not know, 3 a base build that could not be made or a build that
    /// measured nothing.</returns>
    public int Run(TextWriter output, TextWriter error, bool json)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        // The commit-ish the caller named is resolved before anything else is looked at: it is the
        // caller's own input, and one git call settles it before a worktree or a build is made
        // (BaseBuildCache.Of).
        BaseBuild baseBuild;
        try
        {
            baseBuild = TheBaseBuild();
        }
        catch (NotACommitException notACommit)
        {
            // The caller named something the repository does not know: a usage error, and nothing was built
            // (BaseBuildCache.Of).
            error.WriteLine(notACommit.Message);
            return ExitCode.UsageError;
        }
        catch (InvalidOperationException couldNotBeBuilt)
        {
            error.WriteLine(couldNotBeBuilt.Message);
            return ExitCode.EngineError;
        }

        ComparisonReport report;
        try
        {
            report = Measured(baseBuild);
        }
        catch (InvalidOperationException measuredNothing)
        {
            error.WriteLine(measuredNothing.Message);
            return ExitCode.EngineError;
        }

        WriteTo(report, output, json);
        return report.Failed == 0 ? ExitCode.Ok : ExitCode.ScenarioFailed;
    }

    /// <summary>Runs the pairs and judges them, which is the whole of what a comparison measures.</summary>
    /// <exception cref="InvalidOperationException">
    /// This build has no econ.dll to be measured in a process of its own, a build measured nothing a
    /// comparison can use, or what the builds measured cannot be judged.
    /// </exception>
    private ComparisonReport Measured(BaseBuild baseBuild)
    {
        // A pass is `dotnet econ.dll`, so this build has to be one dotnet can be pointed at. A single-file
        // or ahead-of-time published econ is not: it can measure itself, but not in a second process.
        if (!File.Exists(HeadEcon))
        {
            throw new InvalidOperationException(
                "econ bench --against measures this build in a process of its own and needs its econ.dll, "
                + $"and there is none at '{HeadEcon}'. A single-file or ahead-of-time published econ has "
                + "none. Nothing was measured.");
        }

        var runs = PairedRuns.Of(
            PassOf(baseBuild.Econ).Measure, PassOf(HeadEcon).Measure, Pairs, Seed);
        try
        {
            return ComparisonReport.Of(Suite, Machine, AllowedProcessors, baseBuild, runs, Scenarios);
        }
        catch (ArgumentException cannotBeJudged)
        {
            // The numbers come from two other programs' reports, so what cannot be judged about them is an
            // engine error about the measurement and not a mistake in this command line, which is what an
            // ArgumentException out of the verb would read as.
            throw new InvalidOperationException(cannotBeJudged.Message, cannotBeJudged);
        }
    }

    private BenchPass PassOf(string econ) => new(econ, Suite, PassTimeout);

    private static void WriteTo(ComparisonReport report, TextWriter output, bool json)
    {
        if (json)
        {
            output.WriteLine(
                JsonSerializer.Serialize(report, EconJsonContext.Default.ComparisonReport));
        }
        else
        {
            report.WriteTo(output);
        }
    }

    // A pass is `dotnet econ.dll`, so what is needed is the assembly and not the apphost beside it
    // (Environment.ProcessPath): and were econ started as `dotnet econ.dll`, that path would be the dotnet
    // that started it. The entry assembly's own name beside this build is the one answer that is right
    // either way, and not Assembly.Location, which is empty in a single-file app (IL3000). On a single-file
    // or ahead-of-time published build there is no assembly there at all, which Run then refuses.
    private static string EconOfThisBuild() =>
        Assembly.GetEntryAssembly()?.GetName().Name is { } econ
            ? Path.Combine(AppContext.BaseDirectory, econ + ".dll")
            : string.Empty;
}
