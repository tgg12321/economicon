// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The rules a run's world is held to, as its printed summary says them: how often the world checked them,
/// how many checks ran, how many rules there are, how many a page holds and a page of them in check order.
/// Bounded by the same rule as the claims (.claude/rules/visibility.md), and <c>report.json</c> beside it
/// lists every rule.
/// </summary>
internal sealed record RunInvariants(
    int Interval, long Checks, int Total, int Limit, IReadOnlyList<InvariantListed> Listed)
{
    /// <summary>The world's rules, with at most <paramref name="pageSize"/> of them listed.</summary>
    public static RunInvariants Of(World world, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(world);

        var listed = new List<InvariantListed>(int.Min(world.InvariantCount, pageSize));
        for (var order = 0; order < world.InvariantCount && listed.Count < pageSize; order++)
        {
            var registered = world.GetInvariant(order);
            listed.Add(new InvariantListed(registered.Id.ToString(), registered.Module.ToString()));
        }

        return new(world.CheckInterval, world.ChecksRun, world.InvariantCount, pageSize, listed);
    }
}
