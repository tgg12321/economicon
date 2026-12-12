// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// What a reader saw over a run of hand-overs, so a test asserts once instead of inside its loop: how many
/// publications it took, how many held rows from more than one publication, and how many arrived with a tick
/// no later than the one before.
/// </summary>
internal sealed class TakenTrail
{
    internal long Last { get; private set; }

    internal int Takes { get; private set; }

    internal int Torn { get; private set; }

    internal int Backwards { get; private set; }

    /// <summary>
    /// Reads like the frame does, taking whatever is newest whenever it looks and never waiting for the sim,
    /// until it has taken the publication of <paramref name="until"/>, which the hand-over keeps until
    /// someone takes it.
    /// </summary>
    internal static TakenTrail Take(PublicationHandover<TickedRow> handover, long until)
    {
        var trail = new TakenTrail();
        while (trail.Last < until)
        {
            if (!handover.TryTake(out var publication))
            {
                continue;
            }

            trail.Record(publication);
            handover.Release();
        }

        return trail;
    }

    private void Record(in PublishedRows<TickedRow> publication)
    {
        Takes++;
        if (!TickedPublication.IsWhole(publication))
        {
            Torn++;
        }

        if (publication.Tick <= Last)
        {
            Backwards++;
        }

        Last = publication.Tick;
    }
}
