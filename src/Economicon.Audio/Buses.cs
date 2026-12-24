// SPDX-License-Identifier: AGPL-3.0-only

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
public sealed partial class Buses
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

    /// <summary>
    /// The bus a music track that names none plays under, which the engine's own audio pack declares beside
    /// the effects one so a player can set music apart from the rest (work/engine-audio/progress.md, T3).
    /// </summary>
    public static NamespacedId MusicBus => new("economicon.audio:music");

    /// <summary>How many buses this load holds.</summary>
    public int Count => _ids.Length;

    /// <summary>
    /// Whether the last <see cref="Load"/> reported a fault, which leaves no bus at all. A stage that runs
    /// after the buses reads this to tell a load whose bus defs are themselves wrong, where a sound or a
    /// track must not be blamed for the bus it names, from one that simply holds no bus def, where every
    /// sound and track naming a bus is rightly reported (work/engine-audio/progress.md, T13).
    /// </summary>
    internal bool TheTreeFaulted { get; private set; }

    /// <summary>
    /// The bus <paramref name="id"/> names, or no bus at all when this load holds none of that ID.
    /// </summary>
    public Bus Find(NamespacedId id) => _byId.TryGetValue(id, out var at) ? new Bus(at + 1) : default;

    /// <summary>
    /// The bus a def's bus field names, or no bus at all with the fault that says why: the field named
    /// something that is not an ID, or no pack of this load holds a bus of it. A def that names no bus at
    /// all plays on <paramref name="whenNone"/>, and a sound with no bus would escape every volume a player
    /// sets, so that one is reported too.
    /// </summary>
    internal Bus? TheBusOf(BoundDef def, string? named, NamespacedId whenNone, out ContentError? fault)
    {
        ArgumentNullException.ThrowIfNull(def);

        if (named is not null && NamespacedId.ReasonItIsNotAnId(named) is { } wrong)
        {
            fault = AudioFile.Fault(def, ContentErrorKind.WrongFieldType, "bus", wrong);
            return null;
        }

        var id = named is null ? whenNone : new NamespacedId(named);
        var bus = Find(id);
        if (bus.Exists)
        {
            fault = null;
            return bus;
        }

        fault = AudioFile.Fault(
            def,
            ContentErrorKind.FieldOutOfRange,
            "bus",
            named is null
                ? $"No pack holds a bus '{id}', which is the bus a sound that names none plays on."
                : $"No pack holds a bus '{id}'.");
        return null;
    }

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

    private void Forget()
    {
        TheTreeFaulted = false;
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

}
