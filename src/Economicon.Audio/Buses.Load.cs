// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Audio;

// The buses' half that builds the tree out of a load's defs and reports what a pack wrote wrong. Its own
// file because Buses.cs holds the tree a game reads and sets while sound is playing. The type's summary is
// in Buses.cs.
public sealed partial class Buses
{
    /// <summary>
    /// Validates the merged bus defs on the loading thread and builds the tree they describe, reporting the
    /// pack, the file and the line of anything it cannot build: a bus feeding one no pack holds, a bus under
    /// itself, a bus nested too deep, a second bus feeding none, or a volume outside the range a bus takes.
    /// A load that reported anything leaves no bus at all, because a half-built tree would play sounds at
    /// gains nobody wrote.
    /// </summary>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);

        Forget();
        var found = faults.Count;
        var declared = DeclaredIn(defs, faults);
        var feeds = FeedsOf(declared, faults);
        if (faults.Count > found || !HasTheOneRoot(declared, feeds, faults))
        {
            TheTreeFaulted = true;
            return;
        }

        if (Placed(declared, feeds, faults) is { } order)
        {
            Take(declared, feeds, order);
            return;
        }

        TheTreeFaulted = true;
    }

    // The bus defs as the packs wrote them, in load order, with a volume outside the range reported and the
    // bus kept all the same: a bus left out here would read to the checks below as one no pack holds, which
    // would fault every bus feeding it for a mistake it did not make.
    private static List<Declared> DeclaredIn(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        var declared = new List<Declared>();
        foreach (var def in defs)
        {
            if (def.Value is not BusDef bus)
            {
                continue;
            }

            var volume = (float)bus.Volume;
            if (volume is < 0f or > FullVolume)
            {
                faults.Add(Fault(
                    def, ContentErrorKind.FieldOutOfRange, VolumeField, "Expected a number from zero to one."));
            }

            declared.Add(new Declared(def, bus.Feeds, volume));
        }

        return declared;
    }

    // Which bus each one feeds, as a place in the list, or NoBus for one that feeds none at all.
    private static int[] FeedsOf(List<Declared> declared, ICollection<ContentError> faults)
    {
        var places = new Dictionary<NamespacedId, int>(declared.Count);
        for (var bus = 0; bus < declared.Count; bus++)
        {
            places[declared[bus].Def.Id] = bus;
        }

        var feeds = new int[declared.Count];
        for (var bus = 0; bus < declared.Count; bus++)
        {
            feeds[bus] = NoBus;
            if (declared[bus].Feeds is not { } named)
            {
                continue;
            }

            if (NamespacedId.ReasonItIsNotAnId(named) is { } wrong)
            {
                faults.Add(Fault(declared[bus].Def, ContentErrorKind.WrongFieldType, FeedsField, wrong));
            }
            else if (places.TryGetValue(new NamespacedId(named), out var fed))
            {
                feeds[bus] = fed;
            }
            else
            {
                faults.Add(Fault(
                    declared[bus].Def,
                    ContentErrorKind.FieldOutOfRange,
                    FeedsField,
                    $"No pack holds a bus '{named}'."));
            }
        }

        return feeds;
    }

    // Whether exactly one bus feeds no other, which is the root everything else reaches. A load where every
    // bus feeds another has a bus under itself, which Placed reports with the bus it names.
    private static bool HasTheOneRoot(List<Declared> declared, int[] feeds, ICollection<ContentError> faults)
    {
        var root = NoBus;
        for (var bus = 0; bus < declared.Count; bus++)
        {
            if (feeds[bus] != NoBus)
            {
                continue;
            }

            if (root == NoBus)
            {
                root = bus;
                continue;
            }

            faults.Add(Fault(
                declared[bus].Def,
                ContentErrorKind.FieldOutOfRange,
                FeedsField,
                $"Expected the bus this one feeds; '{declared[root].Def.Id}' already feeds none, and one bus "
                    + "is the one every other reaches."));
            return false;
        }

        return true;
    }

    // The buses in the order a gain pass needs them, each after the bus it feeds. Null when a bus is under
    // itself or nested deeper than the engine allows, both of which are reported.
    private static int[]? Placed(List<Declared> declared, int[] feeds, ICollection<ContentError> faults)
    {
        var depth = new int[declared.Count];
        Array.Fill(depth, NotPlaced);
        var order = new int[declared.Count];
        var placed = 0;

        // A pass places every bus whose own bus is already placed, so the deepest chain takes one pass per
        // bus in it. The buses of a load are a handful, so this costs nothing worth a cleverer walk.
        for (var moved = true; moved;)
        {
            moved = false;
            for (var bus = 0; bus < declared.Count; bus++)
            {
                if (depth[bus] != NotPlaced || (feeds[bus] != NoBus && depth[feeds[bus]] == NotPlaced))
                {
                    continue;
                }

                depth[bus] = feeds[bus] == NoBus ? 0 : depth[feeds[bus]] + 1;
                order[placed++] = bus;
                moved = true;
            }
        }

        var refused = false;
        for (var bus = 0; bus < declared.Count; bus++)
        {
            if (depth[bus] == NotPlaced)
            {
                faults.Add(Fault(
                    declared[bus].Def,
                    ContentErrorKind.FieldOutOfRange,
                    FeedsField,
                    $"'{declared[bus].Feeds}' plays under this bus itself, so no volume above it would reach it."));
                refused = true;
            }
            else if (depth[bus] > DeepestNesting)
            {
                faults.Add(Fault(
                    declared[bus].Def,
                    ContentErrorKind.FieldOutOfRange,
                    FeedsField,
                    FormattableString.Invariant(
                        $"This bus is {depth[bus]} buses under the root; at most {DeepestNesting} are allowed.")));
                refused = true;
            }
        }

        return refused ? null : order;
    }

    private static ContentError Fault(BoundDef def, ContentErrorKind kind, string field, string message) =>
        new(kind, ContentStage.Checks, def.WhereOf(field) ?? def.Where, $"Bus '{def.Id}', {field}: {message}")
        {
            Ids = [def.TypeId.ToString(), def.Id.ToString(), field],
        };

    private void Take(List<Declared> declared, int[] feeds, int[] order)
    {
        var count = declared.Count;
        _ids = new NamespacedId[count];
        _feeds = new int[count];
        _volumes = new float[count];
        _muted = new bool[count];
        _gains = new float[count];

        // Where each bus of the load order ended up, so a bus's own bus is named by its new place.
        var places = new int[count];
        for (var at = 0; at < count; at++)
        {
            places[order[at]] = at;
        }

        for (var at = 0; at < count; at++)
        {
            var bus = order[at];
            _ids[at] = declared[bus].Def.Id;
            _feeds[at] = feeds[bus] == NoBus ? NoBus : places[feeds[bus]];
            _volumes[at] = declared[bus].Volume;
            _byId[_ids[at]] = at;
        }

        Settle();
    }

    // A bus def as a pack wrote it, before the bus it feeds is resolved to one of this load's.
    private readonly record struct Declared(BoundDef Def, string? Feeds, float Volume);
}
