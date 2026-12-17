// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a sweep came to over all its worlds: how many there were, how many held, how many did not, and how
/// many met an engine error. A world that broke is counted as failed as well as errored, because it did not
/// hold either; the two counts are both reported, so a reader knows a broken world from one whose claims
/// merely did not hold (goal.md, Sweeps). <c>Bundled</c> is how many of them left a failure bundle, which
/// is how a reader knows there is one to open without walking the worlds.
/// </summary>
internal sealed record SweepTotals(int Worlds, int Passed, int Failed, int Errored, int Bundled)
{
    /// <summary>Nothing swept yet.</summary>
    public static SweepTotals None => new(0, 0, 0, 0, 0);

    /// <summary>Whether every world of the sweep held.</summary>
    public bool Pass => Failed == 0 && Errored == 0;

    /// <summary>These totals with one more world counted.</summary>
    public SweepTotals And(SweptWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        return new SweepTotals(
            Worlds + 1,
            Passed + (world.Pass ? 1 : 0),
            Failed + (world.Pass ? 0 : 1),
            Errored + (world.Errors > 0 ? 1 : 0),
            Bundled + (world.Bundle is null ? 0 : 1));
    }
}
