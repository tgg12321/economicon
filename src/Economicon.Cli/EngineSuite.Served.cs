// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Cli;

/// <summary>
/// The suite's scenario over the serve path, <c>engine:core-load-served</c>: the <c>core-load</c> world of
/// the shipped scenario file, ticked by the same <see cref="ScenarioRun"/> <c>econ serve</c> ticks, with that
/// verb's serve open over it - the connection file written, the thread that accepts clients up - and no
/// client ever connected. A served world ticks only when a client asks it to, so what hosting costs with
/// nobody on it is measured by a host that drives the ticks itself. Its median and 99th percentile are read
/// against plain <c>core-load</c> measured earlier in the same pass, so what being reachable costs a tick is
/// a number of one machine and one pass (goal.md, <c>Performance</c>).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the scenario.</summary>
    public const string CoreLoadServedName = $"{Name}:core-load-served";

    /// <summary>The count the pass reports for the clients that were connected to the served world.</summary>
    public const string ClientsConnectedCountName = "clientsConnected";

    private ScenarioRun? _servedRun;
    private ServedWorld? _served;
    private Thread? _servedListening;
    private WorkerBytes? _servedWorkers;

    /// <summary>
    /// How many ticks the latest pass of <c>core-load-served</c> ran, warm-up and measured, as its own run
    /// counted them, less the fill ticks its start spent; none until it has run.
    /// </summary>
    public long CoreLoadServedTicksRun => (_servedRun?.TicksRun ?? CoreLoadFillTicks) - CoreLoadFillTicks;

    // core-load's own world, ticks and budget with the serve open over it. The host adds no parallel work of
    // its own: the tick cuts core-load's chunks and no others, and the thread that waits for clients does
    // nothing while none comes. The pass carries the world's systems and state as every world scenario does,
    // its ticks, the clients it had, and what the serve itself found wrong.
    private BenchmarkScenario CoreLoadServedScenario() =>
        new(CoreLoadServedName, CoreLoadWarmUpTicks, CoreLoadMeasuredTicks, CoreLoadBudget, StartCoreLoadServed)
        {
            ParallelWork = CoreLoadWork,
            AddedCostLimit = WithinTheRegressionTolerancesOfCoreLoad,
            Systems = () => SystemTimesOf(_servedRun?.World),
            AllocatedOnOtherThreads = () => _servedWorkers?.Read() ?? 0,
            StateHashes = () => StateHashesOf(_servedRun?.World),
            Counts = CoreLoadServedCounts,
            Faults = CoreLoadServedFaults,
        };

    private Dictionary<string, long> CoreLoadServedCounts() =>
        new(StringComparer.Ordinal)
        {
            [TicksRecordedCountName] = CoreLoadServedTicksRun,

            // Read once the pass is over, while the serve is still up: nothing knows the address this serve
            // was opened on, so what this says is that hosting was measured with nobody on it.
            [ClientsConnectedCountName] = _served?.ClientCount ?? 0,
        };

    // A serve that stopped listening mid-pass would have measured a world nobody could have reached, which
    // is not what this scenario claims to measure.
    private IReadOnlyList<string> CoreLoadServedFaults() =>
        _served?.Failed is { } failed ? [failed] : [];

    private Action<long> StartCoreLoadServed(TimeProvider time)
    {
        var run = TheRunOf(
            ScenarioOfTheShippedCoreLoadFile(CoreLoadFillTicks + CoreLoadWarmUpTicks + CoreLoadMeasuredTicks),
            time);
        for (var fill = 0; fill < CoreLoadFillTicks; fill++)
        {
            run.AdvanceTick();
        }

        // The serve of the pass before this one gives its address back and its folder its connection file,
        // so two passes never hold one listener or one half-finished run folder between them.
        DisposeCoreLoadServed();
        _servedRun = run;

        // Nothing reaches this serve to report a failure to, so the serve's own errors go nowhere and are
        // read off Failed as a fault of the pass instead.
        _served = new ServedWorld(run, TextWriter.Null);
        _servedListening = _served.OpenTheServe();
        _servedWorkers = new WorkerBytes(_coreLoadJobs, CoreLoadThreads);
        return _ => AdvancedOrThrew(run);
    }

    private void DisposeCoreLoadServed()
    {
        if (_served is not null && _servedListening is not null)
        {
            _served.EndTheServe(_servedListening);
        }

        _served?.Dispose();
        _served = null;
        _servedListening = null;
        _servedRun?.Dispose();
        _servedRun = null;
    }
}
