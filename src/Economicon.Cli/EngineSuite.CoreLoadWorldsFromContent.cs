// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's fourth many-worlds variant: the same eight full-size <c>core-load</c> worlds the diagnostics
/// variants advance, built from one loaded defs database and reading their world settings out of it
/// (work/m3-world-content/goal.md, *Performance*). It says in its report how many defs that database holds
/// and how many distinct ones the eight worlds between them hold, which is the count that proves a process
/// holds its content once and not once per world.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario whose eight worlds are built from one loaded database and read it for their settings.</summary>
    public const string CoreLoadWorldsFromContent = $"{Name}:core-load-8-worlds-from-content";

    // The report's names for the one database and what the worlds hold of it: loaded is what it came to,
    // held is how many distinct defs the eight worlds reach between them. Equal means one copy for the whole
    // process; eight times means a copy a world.
    private const string DefsLoadedCountName = "defsLoaded";
    private const string DefsHeldByTheWorldsCountName = "defsHeldByTheWorlds";

    // The database the variant's worlds are built from, loaded when the scenario first starts and not in the
    // suite's constructor, so a run of any other scenario neither writes the pack nor loads 20,000 defs. The
    // load is a pass's setup and no tick it measures, as filling the worlds is.
    private CoreLoadWorldsContent? _fromContentDefs;

    private CoreLoadWorlds? _fromContent;

    // No cost limit and a budget of its own: it is the same work as the no-diagnostics variant and is read
    // against the epic's per-world numbers eight times over, not against another scenario's median.
    private BenchmarkScenario CoreLoadWorldsFromContentScenario() =>
        new(
            CoreLoadWorldsFromContent, CoreLoadWorldsWarmUpTicks, CoreLoadWorldsMeasuredTicks,
            CoreLoadWorldsFromContentBudget, StartFromContent)
        {
            ParallelWork = CoreLoadWorldsWork,
            Systems = () => _fromContent?.SystemTimes() ?? [],
            StateHashes = () => StateHashesOf(_fromContent),
            Counts = () => WhatItsDefsCameTo(_fromContent),
        };

    private Action<long> StartFromContent(TimeProvider time)
    {
        _fromContentDefs ??= new CoreLoadWorldsContent();

        return ANewPassOf(
            ref _fromContent, time, withDiagnostics: false, capturing: false, _fromContentDefs.Defs);
    }

    // Read once after a pass, off the tick: counting the distinct defs the worlds reach walks every slot of
    // every world and allocates, which no tick of the scenario does.
    private static Dictionary<string, long> WhatItsDefsCameTo(CoreLoadWorlds? latestPass) =>
        new(StringComparer.Ordinal)
        {
            [DefsLoadedCountName] = latestPass?.DefsLoaded ?? 0,
            [DefsHeldByTheWorldsCountName] = latestPass?.DefsHeldByTheWorlds() ?? 0,
        };
}
