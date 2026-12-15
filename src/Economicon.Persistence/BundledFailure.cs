// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The failure a bundle was written for: the first thing a run failed on, named the way the run's report
/// names it so nothing a report says is lost on the way into a bundle.
/// </summary>
/// <param name="Kind">
/// What kind of failure it was: <see cref="BrokenRule"/>, <see cref="FailedClaim"/> or
/// <see cref="EngineError"/>. A string and not a closed set, so a later kind of failure needs no new format.
/// </param>
/// <param name="Tick">The tick the failure happened in.</param>
/// <param name="Rule">
/// The invariant, the assertion's selector or the system that failed; empty where the kind has none.
/// </param>
/// <param name="Source">Where the rule was registered; empty where the kind has none.</param>
/// <param name="Module">The module the rule or system belongs to; empty where the kind has none.</param>
/// <param name="Message">What the failure said, which is what a reader of the bundle starts from.</param>
public sealed record BundledFailure(
    string Kind, long Tick, string Rule, string Source, string Module, string Message)
{
    /// <summary>An invariant the world broke.</summary>
    public const string BrokenRule = "invariant";

    /// <summary>A claim the scenario made about the world that did not hold.</summary>
    public const string FailedClaim = "claim";

    /// <summary>Anything else that stopped a tick: an overflow, a bug in a system, an engine error.</summary>
    public const string EngineError = "error";
}
