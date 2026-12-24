// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Audio;

/// <summary>
/// The volume buses a content load holds: one tree, whose root every other bus feeds, with a volume and a
/// mute on each that a game sets while sound is playing. The gain a voice plays at is its bus's own volume
/// times every volume above it, so turning the root down turns the whole game down and muting a bus silences
/// everything under it (work/engine-audio/progress.md, T3).
/// </summary>
/// <remarks>
/// Register <see cref="BusDef"/> under <see cref="DefType"/> in the module and pass <see cref="Load"/> to
/// <c>ContentLoad.Of</c> before the sounds' own stage, which resolves the bus each sound names. A mixer holds
/// the buses its voices play under (<see cref="Mixer.Buses"/>) and reads a gain off them as it mixes, so
/// setting a volume or a mute allocates nothing and reaches the very next block mixed. A second
/// <see cref="Load"/> replaces the whole tree, so whatever is playing is stopped first: a voice holds its
/// bus as a place in the load that started it.
/// </remarks>
public sealed class Buses
{
    /// <summary>
    /// How many buses deep under the root a bus may sit. The engine's own pack ships one deep (music and
    /// effects under master); a limit of eight leaves a game and its mods far more nesting than any shipped
    /// mixer tree uses, and keeps a pack from writing a chain whose volumes multiply down to nothing.
    /// </summary>
    public const int DeepestNesting = 8;

    private const float FullVolume = 1f;

    private const string FeedsField = "feeds";

    private const string VolumeField = "volume";

    // What a bus that feeds no other holds for the bus it feeds: the root of the tree.
    private const int NoBus = -1;

    // What a bus holds for its depth before a pass has reached it. A bus still holding it once no pass moves
    // anything is one the root never reaches, which is a bus under itself.
    private const int NotPlaced = -1;

    private readonly Dictionary<NamespacedId, int> _byId = [];

    // The buses in an order where a bus always comes after the one it feeds, so one forward pass over them
    // gives every gain. Parallel arrays rather than a struct: the gain pass reads volumes and mutes alone.
    private NamespacedId[] _ids = [];
    private int[] _feeds = [];
    private float[] _volumes = [];
    private bool[] _muted = [];
    private float[] _gains = [];

    /// <summary>Register <see cref="BusDef"/> under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId DefType => new("engine:bus");

    /// <summary>
    /// The bus a sound that names none plays on: the engine's own effects bus, because a game's sounds are
    /// mostly effects and music is the one a player sets apart (work/engine-audio/progress.md, T3). A load
    /// that holds no bus of this ID refuses every sound that names none, naming this bus.
    /// </summary>
    public static NamespacedId DefaultBus => new("economicon.audio:effects");

    /// <summary>How many buses this load holds.</summary>
    public int Count => _ids.Length;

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
            return;
        }

        if (Placed(declared, feeds, faults) is { } order)
        {
            Take(declared, feeds, order);
        }
    }

    /// <summary>
    /// The bus <paramref name="id"/> names, or no bus at all when this load holds none of that ID.
    /// </summary>
    public Bus Find(NamespacedId id) => _byId.TryGetValue(id, out var at) ? new Bus(at + 1) : default;

    /// <summary>
    /// The <paramref name="at"/>th bus of this load, from 0 to <see cref="Count"/> less one. The order is
    /// the one gains are worked out in: a bus always comes after the bus it feeds, so reading them in order
    /// reads the tree from its root down.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">This load holds no bus in that place.</exception>
    public Bus BusAt(int at)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(at);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(at, _ids.Length);

        return new Bus(at + 1);
    }

    /// <summary>The ID the pack that declared <paramref name="bus"/> gave it.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bus"/> is no bus of this load.</exception>
    public NamespacedId IdOf(Bus bus) => _ids[At(bus)];

    /// <summary>The volume <paramref name="bus"/> is set to, from zero to one.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bus"/> is no bus of this load.</exception>
    public float VolumeOf(Bus bus) => _volumes[At(bus)];

    /// <summary>Whether <paramref name="bus"/> is muted, which silences everything under it too.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bus"/> is no bus of this load.</exception>
    public bool IsMuted(Bus bus) => _muted[At(bus)];

    /// <summary>
    /// Plays <paramref name="bus"/> and everything under it at <paramref name="volume"/> (0 to 1), from the
    /// next block mixed on: a voice already playing changes volume where it has got to rather than starting
    /// again.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="bus"/> is no bus of this load, or <paramref name="volume"/> is outside the range a bus
    /// takes.
    /// </exception>
    public void SetVolume(Bus bus, float volume)
    {
        var at = At(bus);
        if (volume is < 0f or > FullVolume)
        {
            throw new ArgumentOutOfRangeException(
                nameof(volume),
                volume,
                $"The bus '{_ids[at]}' plays at a volume from zero to one.");
        }

        _volumes[at] = volume;
        Settle();
    }

    /// <summary>
    /// Silences <paramref name="bus"/> and everything under it while <paramref name="muted"/>, from the next
    /// block mixed on. A muted voice plays on where it is heard again from, so unmuting restarts nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bus"/> is no bus of this load.</exception>
    public void SetMuted(Bus bus, bool muted)
    {
        _muted[At(bus)] = muted;
        Settle();
    }

    /// <summary>
    /// What a voice on <paramref name="bus"/> is mixed at. Full for no bus at all: a mixer with no content
    /// loaded has no bus to play a sound under, and nothing above such a voice turns it down. This is the
    /// number that answers how loud a voice is really heard: its own volume times this.
    /// </summary>
    public float GainOf(Bus bus)
    {
        var at = bus.Number - 1;
        return (uint)at < (uint)_gains.Length ? _gains[at] : FullVolume;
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

    private void Forget()
    {
        _byId.Clear();
        _ids = [];
        _feeds = [];
        _volumes = [];
        _muted = [];
        _gains = [];
    }

    // The gain every bus plays at: its own volume times the gain of the bus it feeds, and nothing at all for
    // a muted bus, which leaves everything under it at nothing too. The buses are held with every bus after
    // the one it feeds, so one forward pass fills them all and no set allocates.
    private void Settle()
    {
        for (var bus = 0; bus < _gains.Length; bus++)
        {
            var own = _muted[bus] ? 0f : _volumes[bus];
            _gains[bus] = _feeds[bus] == NoBus ? own : own * _gains[_feeds[bus]];
        }
    }

    // Where a bus sits in the arrays, refusing a handle this load gave no bus: unlike a voice, a bus does not
    // end on its own, so a handle that names none is a mistake rather than a sound that finished.
    private int At(Bus bus)
    {
        var at = bus.Number - 1;
        if ((uint)at >= (uint)_ids.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bus), bus, "No bus of this content load.");
        }

        return at;
    }

    // A bus def as a pack wrote it, before the bus it feeds is resolved to one of this load's.
    private readonly record struct Declared(BoundDef Def, string? Feeds, float Volume);
}
