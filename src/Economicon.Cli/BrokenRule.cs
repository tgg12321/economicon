// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One rule a run's world broke, as its report and its printed summary say it. A number a tick could not
/// hold is the engine's own rule broken, so <see cref="Invariant"/> is then <c>engine:overflow</c> and
/// <see cref="Source"/> names the system it came out of (design section 5).
/// </summary>
/// <param name="Invariant">The ID of the rule that was broken.</param>
/// <param name="Source">
/// The ID of the part of the world the failure came out of: the system that overflowed, or the invariant
/// itself where an invariant reported its own rule broken.
/// </param>
/// <param name="Module">The ID of the module that registered <paramref name="Source"/>.</param>
/// <param name="Tick">The tick whose state broke the rule.</param>
/// <param name="Message">What the invariant said, or what the operation that overflowed said about itself.</param>
internal sealed record BrokenRule(string Invariant, string Source, string Module, long Tick, string Message)
{
    /// <summary>The failure as the world reported it.</summary>
    public static BrokenRule Of(InvariantFailure failure) => new(
        failure.Invariant.ToString(),
        failure.Source.ToString(),
        failure.Module.ToString(),
        failure.Tick,
        failure.Message);
}
