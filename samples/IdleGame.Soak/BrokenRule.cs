// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace IdleGame.Soak;

/// <summary>
/// The rule one seed's world broke, as a soak reports it: which invariant it was, which part of the world
/// broke it, which module brought that part, the tick it broke on and what was said about it. A number a
/// tick could not hold is the engine's own rule broken and is reported here like any other.
/// </summary>
/// <param name="Invariant">The ID of the rule that was broken.</param>
/// <param name="Source">The ID of the system or invariant the failure came out of.</param>
/// <param name="Module">The ID of the module that registered that part.</param>
/// <param name="Tick">The tick whose state broke the rule.</param>
/// <param name="Message">What the invariant said was wrong, in its own words.</param>
internal sealed record BrokenRule(string Invariant, string Source, string Module, long Tick, string Message)
{
    /// <summary>The first rule a failed tick found broken, which is the one a soak reports.</summary>
    public static BrokenRule Of(InvariantFailedException failed)
    {
        ArgumentNullException.ThrowIfNull(failed);

        // A failure the engine composed always lists at least one broken rule; one composed from a message
        // alone lists none, and then the message is all there is to say.
        if (failed.Failures.Count == 0)
        {
            return new BrokenRule(string.Empty, string.Empty, string.Empty, failed.Tick, failed.Message);
        }

        var failure = failed.Failures[0];
        return new BrokenRule(
            failure.Invariant.ToString(),
            failure.Source.ToString(),
            failure.Module.ToString(),
            failure.Tick,
            failure.Message);
    }
}
