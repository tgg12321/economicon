// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace TestMod;

/// <summary>
/// The stand-in mod's third benchmark scenario, <c>testmod:sampling</c>: a tick that takes a thousand entity
/// IDs from an allocator of its own and draws each widget's sample from a stream keyed by the mod's own
/// system ID, so what a mod's use of <see cref="RandomSource"/>, <see cref="EntityId"/> and
/// <see cref="EntityIdAllocator"/> costs has a number of its own. Named and budgeted through
/// Economicon.Core's public API alone, as a mod declares its own, and handed to <c>econ bench</c> in-process
/// until the mod loader exists (M6). It keeps what the latest pass made, so nothing a pass made outlives it.
/// </summary>
public sealed class SamplingBenchmark
{
    // The size of one pass. A tick is tens of microseconds rather than milliseconds, so the counts are the
    // order of magnitude diag-load's and entity-ids' are and not fixed-math's: a thousand samples steady a
    // median the clock resolves few ticks of, and 1,101 ticks of tens of microseconds are a fraction of a
    // second of a pass. An odd count of measured ticks puts the median on the middle tick rather than the
    // lower of two.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_001;

    // The world the mod samples in. Which seed it is changes nothing the scenario measures - a draw costs the
    // same from any seed - and fixing it is what makes a pass's counts numbers every machine must reach.
    private static readonly WorldSeed Seed = new(1);

    // Test data for a stand-in mod, not a budget anyone approved. Thirteen Release runs on the owner's PC
    // measured medians of 17.5 to 17.8 us, 99th percentiles to 22.8 us and a slowest tick of 73.0 us
    // (work/m1-rng-ids/progress.md, T16). The median is 1.9x the slowest median measured and the 99th
    // percentile 2.5x the worst, the multipliers the engine's own scenarios use, so a loaded machine never
    // fails this for the machine's sake. The maximum is 2.7x the worst tick measured rather than a frame: at
    // 17.7 us a tick the worst of 1,101 is the operating system taking the core away and not the work, and
    // the maximum is what counts a hitch, so a tighter one would report hitches that are nothing of the sort
    // (EngineSuite, on entity-ids' maximum).
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMicroseconds(34),
        Percentile99: TimeSpan.FromMicroseconds(56),
        Maximum: TimeSpan.FromMicroseconds(200));

    private WidgetSampling? _sampling;

    /// <summary>
    /// The widgets the latest pass passed through its samples; none until it has run. A tick's thousand
    /// samples are the pass's whole work and both draw kinds reach this count, so it says which ticks really
    /// ran: nothing in the loop can be dropped while its count is read here.
    /// </summary>
    public long Passed => _sampling?.Passed ?? 0;

    /// <summary>The mod's scenario; nothing runs until <c>econ bench</c> starts it.</summary>
    public BenchmarkScenario Scenario() =>
        new(Sampling.ToString(), WarmUpTicks, MeasuredTicks, Budget, Start)
        {
            // The widgets the pass passed: the report then says which ticks really ran, in the one number
            // both of a sample's draws and the widget's own ID reach (goal.md, *Agents decide*, on whether a
            // scenario reports extra numbers).
            Produced = () => Passed.ToString(CultureInfo.InvariantCulture),
        };

    // The scenario's name is the mod's own ID for the system that draws (WidgetSampling.Sampler), so the key
    // the report's streams were folded from is one a reader can look up, as the engine's rng-draws scenario
    // names its own (RngDrawsLoad).
    private static NamespacedId Sampling => WidgetSampling.Sampler;

    // A pass of its own for every start, as the mod's other scenarios have: the counts read after a pass are
    // that pass's alone. The loop reads no clock, so the host's is not passed on.
    private Action<long> Start(TimeProvider time)
    {
        var sampling = new WidgetSampling(Seed);
        _sampling = sampling;

        return sampling.RunTick;
    }
}
