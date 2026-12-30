// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Cli;

/// <summary>
/// How long one pass of a suite may run before whoever started it stops the process and says it is stuck
/// (<see cref="BenchPass"/>), read off the suite that pass was handed. It is a stuck-detector and not a
/// budget: what a tick may cost is judged by the scenario's own budget, and this says only when a pass that
/// has not come back is never coming back.
/// </summary>
/// <remarks>
/// Derived rather than declared, so a suite that grows is allowed more and no number has to be raised by
/// hand. A flat two minutes was the whole limit until the engine's own suite went from eleven scenarios to
/// sixteen, and then it stopped healthy passes on hosted runners three pushes in a row - twice on macOS and
/// once on Linux and macOS together (work/m1-jobs/progress.md, T11). Public so the tests that run a pass of
/// their own read the same limit production reads, as <see cref="EngineSuite"/> is public so they can run it.
/// </remarks>
public static class PassTimeLimit
{
    /// <summary>
    /// What a pass is allowed before any tick of it is measured: the runtime's cold start, and whatever its
    /// scenarios build in their own setup, which no budget declares - the engine suite's three diagnostics
    /// variants build and fill 24 worlds of 100,000 entities between them. It is what a flat two minutes
    /// allowed every suite, so no suite is allowed less than it was before this was derived.
    /// </summary>
    private static readonly TimeSpan ColdStartAndSetUp = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How many times over a pass is allowed what its scenarios' budgets allow their ticks. A budget's
    /// maximum is what a tick may cost on the machine the budget was set on, and a hosted runner is slower
    /// than that machine: the gate's build measured 64.9 s on the runners that stopped this pass and
    /// 6.2 s on the owner's PC, 10.5x (work/m1-jobs/progress.md, T11). Three times over puts the engine
    /// suite's limit at 7.5 minutes against a pass measured at 14.3 s here, a margin of about three over
    /// what a runner 10.5x slower would take.
    /// </summary>
    private const int TimesOverForASlowerMachine = 3;

    /// <summary>
    /// The tick a scenario whose budget allows one any time is allowed all the same: two frames at 144 fps,
    /// the most any frame may cost during play (docs/design, section 9). A maximum of
    /// <see cref="TimeSpan.MaxValue"/> is how a scenario says nothing judges its tick (the engine suite's
    /// three diagnostics variants), and a tick count cannot be multiplied by it, so the detector reads the
    /// loosest tick the design allows instead of nothing at all.
    /// </summary>
    private static readonly TimeSpan ATickNoBudgetDeclares = TimeSpan.FromMilliseconds(13.8);

    /// <summary>
    /// The longest limit this will derive. A mod's suite is as long as the mod made it, so a suite can
    /// declare more than any machine would take to run it; waiting longer than an hour for one process is no
    /// detector, and the number says so rather than overflowing.
    /// </summary>
    private static readonly TimeSpan Longest = TimeSpan.FromHours(1);

    /// <summary>
    /// The same on a nightly pass, whose longest scene may take 2,560 frames. The slowest hosted machine so
    /// far would need about 1.52 s for each, scaled from what it took over art-load beside a machine that
    /// finished both: 65 minutes of healthy drawing, where the step has 180 for every scene.
    /// </summary>
    private static readonly TimeSpan LongestOfANightlyPass = TimeSpan.FromMinutes(90);

    /// <summary>
    /// The least a tick is allowed on a nightly pass (<c>econ bench --nightly</c>), whose machines have no GPU:
    /// the processor draws the frame there, and a frame no budget can speak for takes 0.5 to 1.44 s at the
    /// median (GPU-inclusive medians of CI run 51970097027). Read off the budgets alone, the limit was
    /// 2 minutes 24 for 572 such frames and stopped six healthy scenes on hosted Windows and Linux
    /// (CI run 52062082077).
    /// </summary>
    private static readonly TimeSpan AFrameDrawnWithoutAGpu = TimeSpan.FromSeconds(1);

    /// <summary>The limit for one pass of <paramref name="scenarios"/>, the suite it was handed.</summary>
    /// <param name="scenarios">The scenarios the pass measures.</param>
    /// <param name="nightly">Whether it is a nightly pass, whose machines draw without a GPU.</param>
    public static TimeSpan OfAPassOf(IReadOnlyList<BenchmarkScenario> scenarios, bool nightly = false)
    {
        ArgumentNullException.ThrowIfNull(scenarios);

        // Summed in seconds and not in TimeSpans: a suite may declare more than a TimeSpan can hold, and
        // what that should answer is Longest and not an overflow.
        var declared = 0.0;
        foreach (var scenario in scenarios)
        {
            var tick = scenario.Budget.Maximum == TimeSpan.MaxValue
                ? ATickNoBudgetDeclares
                : scenario.Budget.Maximum;
            if (nightly && tick < AFrameDrawnWithoutAGpu)
            {
                tick = AFrameDrawnWithoutAGpu;
            }

            declared += ((double)scenario.WarmUpTicks + scenario.MostMeasuredTicks) * tick.TotalSeconds;
        }

        var allowed = ColdStartAndSetUp.TotalSeconds + (declared * TimesOverForASlowerMachine);
        var longest = nightly ? LongestOfANightlyPass : Longest;
        return allowed < longest.TotalSeconds ? TimeSpan.FromSeconds(allowed) : longest;
    }
}
