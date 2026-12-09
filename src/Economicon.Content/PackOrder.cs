// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The order a set of packs loads in: every pack after the packs it depends on, with ties broken by ordinal
/// pack ID (design section 7). The order is a function of the pack set alone, never of the order the packs
/// were handed over in, so every machine loading the same packs loads them the same way.
/// </summary>
public sealed class PackOrder
{
    private PackOrder(ImmutableArray<OrderedPack> packs) => Packs = packs;

    /// <summary>The packs in the order they load in, each with the reason it sits where it does.</summary>
    public ImmutableArray<OrderedPack> Packs { get; }

    /// <summary>Orders <paramref name="manifests"/>, which have already been read.</summary>
    public static PackOrder Of(ImmutableArray<PackManifest> manifests) =>
        new(Ordered(manifests.IsDefault ? [] : manifests));

    /// <summary>
    /// Kahn's algorithm with the ready set taken in ordinal pack ID order, which gives the ordinally
    /// smallest of the orders that follow every dependency - the one order the ID tie-break names
    /// (progress.md, T7). The packs are sorted by ID first, so a pack is its place in that sorted array
    /// throughout: the ready set is then a heap of those places, where a smaller place is a smaller ID and
    /// no two packs can ever hold the same priority.
    /// </summary>
    private static ImmutableArray<OrderedPack> Ordered(ImmutableArray<PackManifest> manifests)
    {
        var byId = manifests.Sort(static (left, right) => string.CompareOrdinal(left.Id, right.Id));
        var placeOf = new Dictionary<string, int>(byId.Length, StringComparer.Ordinal);
        for (var place = 0; place < byId.Length; place++)
        {
            placeOf[byId[place].Id] = place;
        }

        var waitingOn = new int[byId.Length];
        var releases = new List<int>[byId.Length];
        for (var place = 0; place < byId.Length; place++)
        {
            releases[place] = [];
        }

        for (var place = 0; place < byId.Length; place++)
        {
            foreach (var dependency in byId[place].Dependencies)
            {
                if (placeOf.TryGetValue(dependency.Id, out var on))
                {
                    waitingOn[place]++;
                    releases[on].Add(place);
                }
            }
        }

        var ready = new PriorityQueue<int, int>();
        for (var place = 0; place < byId.Length; place++)
        {
            if (waitingOn[place] == 0)
            {
                ready.Enqueue(place, place);
            }
        }

        var order = ImmutableArray.CreateBuilder<OrderedPack>(byId.Length);
        while (ready.TryDequeue(out var place, out _))
        {
            order.Add(WithReason(byId[place], order.Count == 0 ? null : order[^1].Manifest.Id));
            foreach (var next in releases[place])
            {
                if (--waitingOn[next] == 0)
                {
                    ready.Enqueue(next, next);
                }
            }
        }

        return order.DrainToImmutable();
    }

    /// <summary>
    /// The reason a pack sits where it does, read off the pack loaded just before it: that pack is the
    /// constraint that binds at this place, so when it is one this pack depends on, this pack is here
    /// because it follows it, and otherwise nothing held this pack back and its ID decided.
    /// </summary>
    private static OrderedPack WithReason(PackManifest manifest, string? loadedJustBefore)
    {
        foreach (var dependency in manifest.Dependencies)
        {
            if (string.Equals(dependency.Id, loadedJustBefore, StringComparison.Ordinal))
            {
                return new OrderedPack(manifest, PackOrderReason.FollowsDependency, dependency.Id);
            }
        }

        return new OrderedPack(manifest, PackOrderReason.IdTieBreak, string.Empty);
    }
}
