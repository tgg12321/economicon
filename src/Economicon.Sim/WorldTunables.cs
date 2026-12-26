// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.CompilerServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The tunables of one world: what its modules registered, the store their values live in, and the engine's
/// set-tunable action, which is the only thing that writes that store (design section 9).
/// </summary>
internal sealed partial class WorldTunables(TunableDefaults defaults)
{
    private const int ValueColumn = 0;

    private readonly List<TunableSlot> _registered = [];

    // Read into IDs once for the world being built: a tick never builds the text of a refusal.
    private readonly ActionVerdict _noSuchTunable =
        ActionVerdict.RejectedBecause(new NamespacedId(Tunables.NoSuchTunable));

    private readonly ActionVerdict _wrongType = ActionVerdict.RejectedBecause(new NamespacedId(Tunables.WrongType));

    private readonly ActionVerdict _outOfRange = ActionVerdict.RejectedBecause(new NamespacedId(Tunables.OutOfRange));

    // By row, which is ordinal ID order once the world is built.
    private TunableSlot[] _inRowOrder = [];

    // The registered keys in ascending order with the row each names, so the tick path finds a set's tunable
    // by a binary search over numbers and no dictionary is asked.
    private ulong[] _keys = [];
    private int[] _rowOfKey = [];

    private TableStore? _store;

    internal int Count => _inRowOrder.Length;

    /// <summary>
    /// Takes one tunable of <paramref name="module"/> and hands back what the module gives its systems to
    /// read it with.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <typeparamref name="T"/> is not a type a tunable holds, or <paramref name="default"/> is outside
    /// <paramref name="minimum"/> to <paramref name="maximum"/>. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    internal Tunable<T> Add<T>(NamespacedId id, NamespacedId module, T minimum, T maximum, T @default)
        where T : unmanaged
    {
        var type = TypeOf(typeof(T));
        if (type == TunableValueType.None)
        {
            throw new ArgumentException(
                $"Tunable '{id}' cannot hold {typeof(T)}: a tunable's value is a whole number (long) or a "
                + "Fixed64.",
                nameof(id));
        }

        var lowest = Unsafe.BitCast<T, long>(minimum);
        var highest = Unsafe.BitCast<T, long>(maximum);
        var starting = Unsafe.BitCast<T, long>(@default);

        // Here rather than at the build, so a default no set could ever give names the module that wrote it.
        if (starting < lowest || starting > highest)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Tunable '{id}' has the default {starting}, which is outside its range of "
                    + $"{lowest} to {highest}."),
                nameof(@default));
        }

        // Before the slot is made, so the module reads the content's value out of Tunable{T}.Default for its
        // own setting-up too: a default means one thing wherever it is read (goal.md, T5).
        if (defaults.TryGet(id, out var given))
        {
            starting = FromContent(id, given, type, lowest, highest);
        }

        var slot = new TunableSlot
        {
            Id = id,
            Module = module,
            Type = type,
            Minimum = lowest,
            Maximum = highest,
            Default = starting,
        };

        _registered.Add(slot);
        return new Tunable<T>(slot, this);
    }

    /// <summary>
    /// The starting value a def of the loaded content gives <paramref name="id"/>, checked against what the
    /// module registered: a pack tunes a game's numbers, and cannot give a tunable a kind of value it does
    /// not hold or one outside the range its module allows.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// The def's value is of another kind than the tunable's, or outside the tunable's range. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module as well.
    /// </exception>
    private static long FromContent(
        NamespacedId id, TunableDefault given, TunableValueType type, long lowest, long highest)
    {
        if (given.Type != type)
        {
            throw new WorldLoadException(
                $"Def '{given.Def}' gives tunable '{id}' a {Plainly(given.Type)} default, but the tunable "
                + $"holds {Plainly(type)}.");
        }

        if (given.Value < lowest || given.Value > highest)
        {
            throw new WorldLoadException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Def '{given.Def}' gives tunable '{id}' the default {given.Value}, which is outside its "
                    + $"range of {lowest} to {highest}."));
        }

        return given.Value;
    }

    // What a refusal calls each kind of value, in the words a def file writes it in rather than the engine's
    // type names.
    private static string Plainly(TunableValueType type) =>
        type == TunableValueType.Whole ? "whole-number" : "Fixed64";

    /// <summary>
    /// Adds the tunables to the world being built, once every module has registered: the store their values
    /// live in, the engine's set-tunable action and command type, the inspector view that reads them back,
    /// and the check that nothing else writes that store.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two modules registered one tunable ID, two tunables have one key, or a system or another module's
    /// action declares that it writes the tunables store.
    /// </exception>
    internal void AddToTheWorldBeingBuilt(
        List<StoreRegistration> stores,
        List<SystemRegistration> systems,
        RegisteredCommands commands,
        List<InspectorViewRegistration> inspectorViews)
    {
        if (Build() is { } store)
        {
            stores.Add(new StoreRegistration(store, new NamespacedId(Tunables.Module)));

            // Into the same list a module's view goes into, under the same module the store is registered
            // under: the engine's own view is listed and read exactly as a mod's is, and a second
            // registration of its ID fails the load as any other does.
            inspectorViews.Add(new InspectorViewRegistration(
                new InspectorView(new NamespacedId(Tunables.View), Tunables.ViewTitle, WriteTheTunables),
                new NamespacedId(Tunables.Module)));
        }

        // After the store, so the engine's action declares the write only in a world that has one.
        AddTheSetTunableCommandType(commands);
        RefuseAWriteByAnythingButTheEnginesAction(systems, commands);
    }

    /// <summary>
    /// Registers the engine's set-tunable action and the command type that runs it in
    /// <paramref name="commands"/>, in every world, so a module that names
    /// <see cref="Tunables.CommandType"/> fails the world's load as any second registration does. It
    /// declares the tunables store only in a world that has one: in a world whose packs registered no
    /// tunable there is no store to write, and every set is refused for
    /// <see cref="Tunables.NoSuchTunable"/>.
    /// </summary>
    private void AddTheSetTunableCommandType(RegisteredCommands commands)
    {
        var id = new NamespacedId(Tunables.CommandType);
        var module = new NamespacedId(Tunables.Module);
        var index = commands.Actions.Count;
        commands.Actions.Add(new CommandRegistration(id, module)
        {
            Writes = _store is null ? [] : [new NamespacedId(Tunables.Store)],
        });

        var action = new WorldAction<SetTunable>(id, index, new SetTunableAction(this));
        commands.Types.Add(new CommandType<SetTunable>(id, module, action, ReadSet, target: null, commands));
    }

    // The payload reader of the engine's own command type, as a method of this world's tunables rather than
    // a static one: Roslyn keeps the delegate it makes of a static method in a static field of the assembly
    // the conversion is written in, and a simulation assembly holds no static state a world could reach
    // (the determinism rule). A mod's own assembly is free to hand in its struct's generated Read.
    private SetTunable ReadSet(ref ByteReader reader) => SetTunable.Read(ref reader);

    /// <summary>
    /// Makes the world's tunables store once every module has registered: one row per tunable, in ordinal ID
    /// order whatever order the modules registered them in, each holding the tunable's default. A world
    /// whose packs registered no tunable gets none, as it gets no store of anything else they did not bring.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two modules registered one tunable ID, or two tunables of the world have one key.
    /// </exception>
    private TableStore? Build()
    {
        if (_registered.Count == 0)
        {
            return null;
        }

        _inRowOrder = _registered.ToArray();
        var ids = new NamespacedId[_inRowOrder.Length];
        for (var i = 0; i < ids.Length; i++)
        {
            ids[i] = _inRowOrder[i].Id;
        }

        // The rows in ordinal ID order, so two worlds of the same packs hold the same row whatever order
        // their modules registered in and a value a save carries means the same tunable either way. Sorted
        // also puts two registrations of one ID next to each other.
        Array.Sort(ids, _inRowOrder);
        RefuseAnIdTwoModulesRegistered(ids);

        _keys = new ulong[_inRowOrder.Length];
        _rowOfKey = new int[_inRowOrder.Length];
        for (var row = 0; row < _inRowOrder.Length; row++)
        {
            _inRowOrder[row].Row = row;
            _keys[row] = _inRowOrder[row].Id.Key;
            _rowOfKey[row] = row;
        }

        Array.Sort(_keys, _rowOfKey);
        RefuseAKeyTwoTunablesShare();

        _store = new TableStore(new NamespacedId(Tunables.Store), _inRowOrder.Length, typeof(long));
        var values = _store.Write<long>(ValueColumn);
        for (var row = 0; row < _inRowOrder.Length; row++)
        {
            values[row] = _inRowOrder[row].Default;
        }

        return _store;
    }

    /// <summary>
    /// Refuses a system or an action of a module that declared it writes the tunables store. A value changes
    /// only through <see cref="Tunables.CommandType"/>, so the engine's own action is the one thing in a
    /// world that writes it: whoever else declares the write is told at the load rather than refused in a
    /// tick, or worse, moving a value a replay of the same commands would not.
    /// </summary>
    /// <exception cref="WorldLoadException">A system or another module's action declares the write.</exception>
    private static void RefuseAWriteByAnythingButTheEnginesAction(
        List<SystemRegistration> systems, RegisteredCommands commands)
    {
        var store = new NamespacedId(Tunables.Store);
        var engine = new NamespacedId(Tunables.Module);
        foreach (var system in systems)
        {
            if (Names(system.Declaration.Writes, store))
            {
                throw new WorldLoadException(
                    $"System '{system.Declaration.Id}' of module '{system.Module}' declares that it writes "
                    + $"store '{store}': a tunable's value changes only through a '{Tunables.CommandType}' "
                    + "command, and a system that reads one names that store among the stores it reads.");
            }
        }

        foreach (var action in commands.Actions)
        {
            if (action.Module != engine && Names(action.Writes, store))
            {
                throw new WorldLoadException(
                    $"Action '{action.Id}' of module '{action.Module}' declares that it writes store "
                    + $"'{store}': a tunable's value changes only through a '{Tunables.CommandType}' command.");
            }
        }
    }

    /// <summary>One of the world's tunables as a host reads it: its row is its place in ID order.</summary>
    internal TunableSetting SettingAt(int row)
    {
        var slot = _inRowOrder[row];
        return new TunableSetting(slot.Id, slot.Type, slot.Minimum, slot.Maximum, ValueAt(row));
    }

    /// <summary>
    /// The value in <paramref name="row"/>, read through the store, so the world's store access check holds
    /// whoever asks to what it declared.
    /// </summary>
    internal long ValueAt(int row) => _store!.Read<long>(ValueColumn)[row];

    /// <summary>
    /// Whether the set may be applied: the key names a tunable of this world, the value is of that
    /// tunable's type, and it is within the range the tunable was registered with.
    /// </summary>
    internal ActionVerdict VerdictOn(in SetTunable set)
    {
        var at = Array.BinarySearch(_keys, set.TunableKey);
        if (at < 0)
        {
            return _noSuchTunable;
        }

        var slot = _inRowOrder[_rowOfKey[at]];
        if (slot.Type != set.Type)
        {
            return _wrongType;
        }

        return set.Value < slot.Minimum || set.Value > slot.Maximum ? _outOfRange : ActionVerdict.Accepted;
    }

    /// <summary>Puts the set's value in its tunable's row, which its verdict has accepted.</summary>
    internal void Apply(in SetTunable set) =>
        _store!.Write<long>(ValueColumn)[_rowOfKey[Array.BinarySearch(_keys, set.TunableKey)]] = set.Value;

    private void RefuseAnIdTwoModulesRegistered(NamespacedId[] ids)
    {
        for (var i = 1; i < ids.Length; i++)
        {
            if (ids[i] != ids[i - 1])
            {
                continue;
            }

            // The two modules in ID order: equal IDs sort in either order, and what a host prints may not
            // depend on which module happened to register first.
            var left = _inRowOrder[i - 1].Module;
            var right = _inRowOrder[i].Module;
            throw new WorldLoadException(
                $"Two tunables have the tunable ID '{ids[i]}': one from module "
                + $"'{(left <= right ? left : right)}' and one from module "
                + $"'{(left <= right ? right : left)}'.");
        }
    }

    // A set names its tunable by the ID's 64-bit key, so two IDs that share a key would be one tunable to
    // every command and every replay. Checked at the load, where it is one message to the pack that collided
    // rather than a desync nobody can place (the Space Engineers API says the same of its hashed string IDs:
    // work/m2-commands-events/progress.md, T7).
    private void RefuseAKeyTwoTunablesShare()
    {
        for (var i = 1; i < _keys.Length; i++)
        {
            if (_keys[i] == _keys[i - 1])
            {
                throw new WorldLoadException(
                    $"Tunables '{_inRowOrder[_rowOfKey[i - 1]].Id}' and '{_inRowOrder[_rowOfKey[i]].Id}' have "
                    + "the same 64-bit key, so a command could not say which of them it sets. Rename one of "
                    + "them.");
            }
        }
    }

    private static bool Names(IReadOnlyList<NamespacedId> declared, NamespacedId store)
    {
        for (var i = 0; i < declared.Count; i++)
        {
            if (declared[i] == store)
            {
                return true;
            }
        }

        return false;
    }

    private static TunableValueType TypeOf(Type type) =>
        type == typeof(long) ? TunableValueType.Whole
        : type == typeof(Fixed64) ? TunableValueType.Fixed
        : TunableValueType.None;
}
