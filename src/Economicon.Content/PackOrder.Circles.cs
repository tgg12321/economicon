// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// Finding the packs that depend on each other in a circle. Kept apart from the ordering itself because it
/// answers a different question: the ordering says which packs could not be placed, while this says which of
/// them are the circle and which merely depend on one - the difference between a fault and a follow-on.
/// </summary>
public sealed partial class PackOrder
{
    /// <summary>
    /// Every group of packs that depend on each other, directly or through the others, each group given as
    /// the places of its packs in ascending order (so in ordinal pack ID order). A pack that only depends on
    /// such a group is in none of them: it is not part of any circle, so it gets no fault of its own.
    /// </summary>
    /// <remarks>
    /// Tarjan's strongly-connected-components algorithm, walked with an explicit stack rather than by
    /// recursion: a pack set is untrusted input and its dependency chains can be as long as the set, which
    /// recursion would turn into a stack overflow (design section 8). Groups come out in the order their
    /// walks finish, and the walk enters packs by place, so the result is a function of the pack set alone.
    /// </remarks>
    private static ImmutableArray<ImmutableArray<int>> Circles(
        ImmutableArray<PackManifest> packs,
        Dictionary<string, int> placeOf)
    {
        var walk = new Walk(packs.Length);
        var circles = ImmutableArray.CreateBuilder<ImmutableArray<int>>();
        for (var root = 0; root < packs.Length; root++)
        {
            if (walk.Entered[root] >= 0)
            {
                continue;
            }

            walk.Pending.Push((root, 0));
            while (walk.Pending.Count > 0)
            {
                var (place, from) = walk.Pending.Pop();
                if (from == 0)
                {
                    walk.Enter(place);
                }

                if (Descend(walk, packs[place].Dependencies, placeOf, place, from))
                {
                    continue;
                }

                if (walk.Entered[place] == walk.Lowest[place] &&
                    walk.Circle(place, DependsOnItself(packs[place])) is { } circle)
                {
                    circles.Add(circle);
                }

                walk.CarryUpTo(place);
            }
        }

        return circles.DrainToImmutable();
    }

    /// <summary>A pack that names itself among its dependencies is a circle of one pack.</summary>
    private static bool DependsOnItself(PackManifest pack)
    {
        foreach (var dependency in pack.Dependencies)
        {
            if (string.Equals(dependency.Id, pack.Id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Walks the pack's dependencies from <paramref name="from"/> on. Returns <see langword="true"/> when it
    /// stopped to walk a pack not yet entered, which is where a recursive version would call itself: the
    /// pack is left on the pending stack to be taken up again at the dependency after that one.
    /// </summary>
    private static bool Descend(
        Walk walk,
        ImmutableArray<PackDependency> dependencies,
        Dictionary<string, int> placeOf,
        int place,
        int from)
    {
        for (var at = from; at < dependencies.Length; at++)
        {
            // A dependency no pack in the set declares is its own fault, reported by the fault pass; there is
            // no pack here for a circle to run through.
            if (!placeOf.TryGetValue(dependencies[at].Id, out var child))
            {
                continue;
            }

            if (walk.Entered[child] < 0)
            {
                walk.Pending.Push((place, at + 1));
                walk.Pending.Push((child, 0));
                return true;
            }

            if (walk.Open[child] && walk.Entered[child] < walk.Lowest[place])
            {
                walk.Lowest[place] = walk.Entered[child];
            }
        }

        return false;
    }

    /// <summary>What one walk of the dependency graph has reached so far.</summary>
    private sealed class Walk
    {
        public Walk(int packs)
        {
            Entered = new int[packs];
            Entered.AsSpan().Fill(-1);
            Lowest = new int[packs];
            Open = new bool[packs];
        }

        /// <summary>When each pack was entered, counting from the first, or -1 for one not yet entered.</summary>
        public int[] Entered { get; }

        /// <summary>The earliest entry this pack can reach by following dependencies.</summary>
        public int[] Lowest { get; }

        /// <summary>Whether the pack is on <see cref="Reached"/>, so a dependency on it closes a circle.</summary>
        public bool[] Open { get; }

        /// <summary>The packs entered and not yet grouped, oldest first.</summary>
        public List<int> Reached { get; } = [];

        /// <summary>Each pack still to walk, with the dependency of it to take up next.</summary>
        public Stack<(int Place, int From)> Pending { get; } = new();

        private int Entries { get; set; }

        public void Enter(int place)
        {
            Entered[place] = Entries;
            Lowest[place] = Entries;
            Entries++;
            Reached.Add(place);
            Open[place] = true;
        }

        /// <summary>
        /// The group of packs that reach each other through <paramref name="place"/>, taken off
        /// <see cref="Reached"/>, or <see langword="null"/> when the group is one pack that is in no circle,
        /// which is what every pack outside a circle gives.
        /// </summary>
        public ImmutableArray<int>? Circle(int place, bool dependsOnItself)
        {
            var from = Reached.LastIndexOf(place);
            var group = Reached.GetRange(from, Reached.Count - from);
            foreach (var member in group)
            {
                Open[member] = false;
            }

            Reached.RemoveRange(from, Reached.Count - from);
            group.Sort();
            return group.Count > 1 || dependsOnItself ? [.. group] : null;
        }

        /// <summary>Carries what the pack could reach up to the pack whose dependency it is.</summary>
        public void CarryUpTo(int place)
        {
            if (Pending.Count > 0)
            {
                var (parent, _) = Pending.Peek();
                if (Lowest[place] < Lowest[parent])
                {
                    Lowest[parent] = Lowest[place];
                }
            }
        }
    }
}
