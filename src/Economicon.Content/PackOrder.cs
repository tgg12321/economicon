// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The order a set of packs loads in: every pack after the packs it depends on, with ties broken by ordinal
/// pack ID (design section 7). The order is a function of the pack set alone, never of the order the packs
/// were handed over in, so every machine loading the same packs loads them the same way. This is stage (a)'s
/// second step, ordering: it runs on manifests that have already been read, and gives either the order or
/// the faults that make an order impossible, never both.
/// </summary>
public sealed partial class PackOrder
{
    private PackOrder(ImmutableArray<OrderedPack> packs, ImmutableArray<ContentError> errors)
    {
        Packs = packs;
        Errors = errors;
    }

    /// <summary>
    /// The packs in the order they load in, each with the reason it sits where it does. Empty when
    /// <see cref="Errors"/> is not: a pack set with a load-order fault has no load order.
    /// </summary>
    public ImmutableArray<OrderedPack> Packs { get; }

    /// <summary>Every load-order fault, by pack and then by the line it is at.</summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>Whether the packs could be ordered.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Orders <paramref name="manifests"/>, which have already been read, for a game at
    /// <paramref name="game"/>.
    /// </summary>
    /// <param name="manifests">The packs to order. Their IDs must be distinct: reading refuses a set that
    /// claims one ID twice before ordering is reached.</param>
    /// <param name="game">
    /// The version of the game that is running, which the engine does not know and the game passes in. When
    /// it is <see langword="null"/> no pack's compatible game versions are checked, and the caller reports
    /// that check as not run.
    /// </param>
    /// <param name="playerOrder">
    /// The order the player chose, as pack IDs, which replaces the ID tie-break. It must name every pack
    /// exactly once: a player order naming a pack that is not there, leaving one out or naming one twice is
    /// the caller's own mistake, not a fault of any pack, and is refused. Leave it empty to order by ID.
    /// </param>
    /// <exception cref="ArgumentException">
    /// <paramref name="manifests"/> claims one pack ID twice, or <paramref name="playerOrder"/> does not
    /// name every pack exactly once.
    /// </exception>
    public static PackOrder Of(
        ImmutableArray<PackManifest> manifests,
        PackVersion? game = null,
        ImmutableArray<string> playerOrder = default)
    {
        var packs = (manifests.IsDefault ? [] : manifests)
            .Sort(static (left, right) => string.CompareOrdinal(left.Id, right.Id));
        var placeOf = PlaceOf(packs);
        var chosen = playerOrder.IsDefault ? [] : playerOrder;
        if (!chosen.IsEmpty)
        {
            Refuse(packs, placeOf, chosen);
        }

        var faults = ImmutableArray.CreateBuilder<ContentError>();
        PackFaults(packs, placeOf, game, faults);
        var circles = Circles(packs, placeOf);
        CircleFaults(packs, circles, faults);
        if (!chosen.IsEmpty)
        {
            PlayerOrderFaults(packs, placeOf, circles, chosen, faults);
        }

        if (faults.Count > 0)
        {
            return new PackOrder([], ContentError.ByPlace(faults));
        }

        return chosen.IsEmpty
            ? new PackOrder(Ordered(packs, placeOf), [])
            : new PackOrder(AsChosen(packs, placeOf, chosen), []);
    }

    /// <summary>
    /// Where each pack sits once the packs are sorted by ordinal ID, which is how a pack is named throughout
    /// the ordering: a smaller place is a smaller ID. Looked up by ID and never enumerated, so no result
    /// depends on the order a hash table hands its keys back in.
    /// </summary>
    private static Dictionary<string, int> PlaceOf(ImmutableArray<PackManifest> packs)
    {
        var placeOf = new Dictionary<string, int>(packs.Length, StringComparer.Ordinal);
        for (var place = 0; place < packs.Length; place++)
        {
            if (!placeOf.TryAdd(packs[place].Id, place))
            {
                throw new ArgumentException(
                    $"two packs to order call themselves '{packs[place].Id}'; reading refuses a duplicate " +
                    "pack ID before ordering is reached",
                    nameof(packs));
            }
        }

        return placeOf;
    }

    /// <summary>
    /// The faults of each pack read off the pack set: it works with game versions that do not include the
    /// game that is running, it depends on a pack the set has not, or it depends on a pack the set has at a
    /// version outside the ones it says it needs. All three are found in one pass over the packs in ID
    /// order, so the faults come out in an order the pack set alone decides.
    /// </summary>
    private static void PackFaults(
        ImmutableArray<PackManifest> packs,
        Dictionary<string, int> placeOf,
        PackVersion? game,
        ImmutableArray<ContentError>.Builder faults)
    {
        foreach (var pack in packs)
        {
            if (game is { } running && !pack.GameVersions.Allows(running))
            {
                faults.Add(new ContentError(
                    ContentErrorKind.GameVersionMismatch,
                    ContentStage.Ordering,
                    pack.GameVersionsWhere,
                    $"pack '{pack.Id}' works with game versions {pack.GameVersions} and the game running " +
                    $"is {running}")
                {
                    Ids = [pack.Id],
                });
            }

            DependencyFaults(pack, packs, placeOf, faults);
        }
    }

    /// <summary>
    /// What one pack's dependency entries get wrong about the set they load with: a pack the set has not, or
    /// a pack it has at a version outside the ones the entry says it needs. One entry gives at most one of
    /// the two - a dependency the set has not has no version to check, and the missing pack is the one thing
    /// the modder must fix - and an entry naming a pack twice is checked once for each entry, at that
    /// entry's own line (questions.md, A6).
    /// </summary>
    private static void DependencyFaults(
        PackManifest pack,
        ImmutableArray<PackManifest> packs,
        Dictionary<string, int> placeOf,
        ImmutableArray<ContentError>.Builder faults)
    {
        foreach (var dependency in pack.Dependencies)
        {
            if (!placeOf.TryGetValue(dependency.Id, out var place))
            {
                faults.Add(new ContentError(
                    ContentErrorKind.MissingDependency,
                    ContentStage.Ordering,
                    dependency.Where,
                    $"pack '{pack.Id}' depends on pack '{dependency.Id}', which is not among the packs " +
                    "being loaded")
                {
                    Ids = [pack.Id, dependency.Id],
                });
                continue;
            }

            // An entry that names a pack by ID alone asks for no versions of it, so there is nothing to
            // check: it works with any version, as every entry did before a range could be written.
            var found = packs[place].Version;
            if (dependency.Versions is { } wanted && !wanted.Allows(found))
            {
                faults.Add(new ContentError(
                    ContentErrorKind.DependencyVersionMismatch,
                    ContentStage.Ordering,
                    dependency.VersionsWhere,
                    $"pack '{pack.Id}' needs pack '{dependency.Id}' at versions {wanted} and the one being " +
                    $"loaded is {found}")
                {
                    Ids = [pack.Id, dependency.Id],
                });
            }
        }
    }

    /// <summary>
    /// One fault for each circle of packs, naming every pack in it, and placed at the dependency entry that
    /// closes the circle in the ordinally first of those packs: that is the one line a modder can change to
    /// break it.
    /// </summary>
    private static void CircleFaults(
        ImmutableArray<PackManifest> packs,
        ImmutableArray<ImmutableArray<int>> circles,
        ImmutableArray<ContentError>.Builder faults)
    {
        foreach (var circle in circles)
        {
            var first = packs[circle[0]];
            var ids = circle.Select(place => packs[place].Id).ToImmutableArray();
            faults.Add(new ContentError(
                ContentErrorKind.DependencyCycle,
                ContentStage.Ordering,
                ClosingEntry(first, circle, packs),
                $"these packs depend on each other in a circle, so none of them can load first: " +
                $"{string.Join(", ", ids)}")
            {
                Ids = ids,
            });
        }
    }

    /// <summary>The first dependency entry of the pack that names another pack of the same circle.</summary>
    private static ContentLocation ClosingEntry(
        PackManifest pack,
        ImmutableArray<int> circle,
        ImmutableArray<PackManifest> packs)
    {
        foreach (var dependency in pack.Dependencies)
        {
            foreach (var place in circle)
            {
                if (string.Equals(packs[place].Id, dependency.Id, StringComparison.Ordinal))
                {
                    return dependency.Where;
                }
            }
        }

        return pack.Where;
    }

    /// <summary>
    /// Kahn's algorithm with the ready set taken in ordinal pack ID order, which gives the ordinally
    /// smallest of the orders that follow every dependency - the one order the ID tie-break names
    /// (progress.md, T7). The ready set is a heap of places in the ID-sorted array, so a smaller place is a
    /// smaller ID and no two packs can ever hold the same priority.
    /// </summary>
    private static ImmutableArray<OrderedPack> Ordered(
        ImmutableArray<PackManifest> packs,
        Dictionary<string, int> placeOf)
    {
        var waitingOn = new int[packs.Length];
        var releases = new List<int>[packs.Length];
        for (var place = 0; place < packs.Length; place++)
        {
            releases[place] = [];
        }

        for (var place = 0; place < packs.Length; place++)
        {
            foreach (var dependency in packs[place].Dependencies)
            {
                waitingOn[place]++;
                releases[placeOf[dependency.Id]].Add(place);
            }
        }

        var ready = new PriorityQueue<int, int>();
        for (var place = 0; place < packs.Length; place++)
        {
            if (waitingOn[place] == 0)
            {
                ready.Enqueue(place, place);
            }
        }

        var order = ImmutableArray.CreateBuilder<OrderedPack>(packs.Length);
        while (ready.TryDequeue(out var place, out _))
        {
            order.Add(WithReason(packs[place], order.Count == 0 ? null : order[^1].Manifest.Id));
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
