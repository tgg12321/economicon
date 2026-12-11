// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One claim of a scenario that did not hold, as the printed summary of a run says it: what it was about,
/// the tick it was about, and both values as the text they are written in. The values are text here and in
/// their own type in <c>report.json</c>, which is where a tool reads them: the summary is a line a person or
/// an agent reads at a glance, and a hash is text in either file.
/// </summary>
/// <param name="Select">The selector, or <c>hash</c> for a claim about the world hash.</param>
/// <param name="Tick">The tick the claim was about.</param>
/// <param name="Expected">The value the scenario expected.</param>
/// <param name="Actual">The value the world held there, or null where the run never reached that tick.</param>
internal sealed record FailedClaim(string Select, long Tick, string Expected, string? Actual)
{
    /// <summary>The claim as it stands after the run, with both values written as their kind writes them.</summary>
    public static FailedClaim Of(JudgedAssertion claim)
    {
        ArgumentNullException.ThrowIfNull(claim);

        return new(
            claim.Selector,
            claim.Tick,
            AssertedValue.Written(claim.Kind, claim.Expected),
            claim.Judged ? AssertedValue.Written(claim.Kind, claim.Actual) : null);
    }
}
