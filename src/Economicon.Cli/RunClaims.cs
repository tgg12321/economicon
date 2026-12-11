// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a run's claims came to, as its printed summary says it: how many there were, how many did not hold,
/// and a page of those. Bounded on purpose - a scenario of a thousand claims must not fill a shell
/// (.claude/rules/visibility.md) - and <c>report.json</c> beside it holds every claim.
/// </summary>
internal sealed record RunClaims(int Total, int Failed, IReadOnlyList<FailedClaim> Listed)
{
    /// <summary>The claims of a run, with at most <paramref name="pageSize"/> of the failed ones listed.</summary>
    public static RunClaims Of(ReadOnlySpan<JudgedAssertion> claims, int pageSize)
    {
        var failed = 0;
        var listed = new List<FailedClaim>();
        foreach (var claim in claims)
        {
            if (claim.Held)
            {
                continue;
            }

            failed++;
            if (listed.Count < pageSize)
            {
                listed.Add(FailedClaim.Of(claim));
            }
        }

        return new(claims.Length, failed, listed);
    }
}
