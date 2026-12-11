// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The rules a run's world broke, as its printed summary says them: how many there were, how many a page
/// holds and a page of them. Bounded by the same rule as the claims and the errors
/// (.claude/rules/visibility.md), and <c>report.json</c> beside it holds every one. The page is the
/// scenario's own page size, which is how a reader asks for more or fewer of them.
/// </summary>
internal sealed record RunBrokenRules(int Total, int Limit, IReadOnlyList<BrokenRule> Listed)
{
    /// <summary>The rules broken, with at most <paramref name="pageSize"/> of them listed.</summary>
    public static RunBrokenRules Of(IReadOnlyList<InvariantFailure> broken, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(broken);

        var listed = new List<BrokenRule>(int.Min(broken.Count, pageSize));
        for (var i = 0; i < broken.Count && listed.Count < pageSize; i++)
        {
            listed.Add(BrokenRule.Of(broken[i]));
        }

        return new(broken.Count, pageSize, listed);
    }
}
