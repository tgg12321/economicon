// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// Every player setting one game run knows: what the engine, the game and each mod declared, and what the
/// player has each one set to. A declarer is handed a <see cref="WholeSetting"/> or a
/// <see cref="ChoiceSetting"/> of its own and reads the value through that, so nothing on a frame looks a
/// setting up by its ID. A set is a player's doing and happens off the frame path, so it is the one place
/// that works by ID (work/window-settings/goal.md, *Settings are declared*).
/// </summary>
/// <remarks>
/// Nothing here belongs to the simulation: a player setting may never reach world state, which is why the
/// settings live downstream of every simulation assembly.
/// </remarks>
public sealed class PlayerSettings
{
    private readonly Dictionary<NamespacedId, SettingSlot> _declared = [];
    private readonly List<SettingSlot> _rows = [];
    private readonly List<long> _values = [];

    // The key the player moved each rebound action onto. An action no loaded pack names is kept here all the
    // same, because a mod that is not loaded this run may name it the next
    // (work/window-settings/goal.md, *A missing mod's settings are kept*).
    private readonly Dictionary<NamespacedId, Key> _reboundKeys = [];

    // Raised by a set and taken by the next save, so that several sets made before one save are written once
    // and a save with nothing to write touches no file (work/window-settings/questions.md, A2).
    private bool _changed;

    /// <summary>
    /// Declares a whole-number setting: a display to open on, an interface scale, a volume. The declarer
    /// keeps what it gets back and reads the value through it.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <param name="minimum">The lowest value a set may give it.</param>
    /// <param name="maximum">The highest value a set may give it.</param>
    /// <param name="default">What it stands at until a set, and what a reset returns it to.</param>
    /// <param name="effect">
    /// When a set reaches whoever reads it. A declarer that reads the value every frame leaves this at
    /// <see cref="SettingEffect.AtOnce"/>; one whose value was built into something at the last start says
    /// <see cref="SettingEffect.AtTheNextStart"/>, and a set answers with it.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Something already declared <paramref name="id"/>, <paramref name="maximum"/> is below
    /// <paramref name="minimum"/>, or <paramref name="default"/> is outside the range.
    /// </exception>
    public WholeSetting DeclareWhole(
        NamespacedId id, long minimum, long maximum, long @default, SettingEffect effect = SettingEffect.AtOnce)
    {
        RefuseASecondDeclaration(id);
        if (maximum < minimum)
        {
            throw new ArgumentException(
                $"Setting '{id}' was declared with a highest value of {maximum}, below its lowest, {minimum}.",
                nameof(maximum));
        }

        if (@default < minimum || @default > maximum)
        {
            throw new ArgumentException(
                $"Setting '{id}' was declared with the default {@default}, outside its range {minimum} to "
                + $"{maximum}.",
                nameof(@default));
        }

        return new WholeSetting(Add(id, SettingKind.Whole, effect, minimum, maximum, @default, []), this);
    }

    /// <summary>
    /// Declares a setting that stands at one of <paramref name="options"/>: a window mode, a language. The
    /// options are written as they are, so they are the names the saved file and every command use.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <param name="options">What it may stand at, in the order a screen shows them.</param>
    /// <param name="default">Which option it stands at until a set.</param>
    /// <param name="effect"><inheritdoc cref="DeclareWhole" path="/param[@name='effect']"/></param>
    /// <exception cref="ArgumentException">
    /// Something already declared <paramref name="id"/>, <paramref name="options"/> is empty, or
    /// <paramref name="default"/> is not one of them.
    /// </exception>
    public ChoiceSetting DeclareChoice(
        NamespacedId id,
        ImmutableArray<string> options,
        string @default,
        SettingEffect effect = SettingEffect.AtOnce)
    {
        RefuseASecondDeclaration(id);
        if (options.IsDefaultOrEmpty)
        {
            throw new ArgumentException(
                $"Setting '{id}' was declared as a choice with no options to choose from.", nameof(options));
        }

        var chosen = options.IndexOf(@default);
        if (chosen < 0)
        {
            throw new ArgumentException(
                $"Setting '{id}' was declared with the default '{@default}', which is not one of its options "
                + $"({string.Join(", ", options)}).",
                nameof(@default));
        }

        var slot = Add(id, SettingKind.Choice, effect, 0, options.Length - 1, chosen, options);
        return new ChoiceSetting(slot, this);
    }

    /// <summary>
    /// Sets a whole-number setting, and says when the change reaches whoever reads it: at once, or at the
    /// next start for a setting declared that way.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <param name="value">What to set it to, within the range it was declared with.</param>
    /// <returns>When the new value reaches whoever declared it.</returns>
    /// <exception cref="ArgumentException">
    /// Nothing declared <paramref name="id"/>, it was declared as a choice, or <paramref name="value"/> is
    /// outside its range. A refused set changes nothing.
    /// </exception>
    public SettingEffect SetWhole(NamespacedId id, long value)
    {
        var slot = Declared(id, SettingKind.Whole);
        var refusal = TrySetWhole(slot, value);
        if (refusal is not null)
        {
            throw new ArgumentException(refusal, nameof(value));
        }

        _changed = true;
        return slot.Effect;
    }

    /// <summary>
    /// Sets a choice setting to one of its options, and says when the change reaches whoever reads it: at
    /// once, or at the next start for a setting declared that way.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <param name="option">Which option to set it to, as it was declared.</param>
    /// <returns>When the new value reaches whoever declared it.</returns>
    /// <exception cref="ArgumentException">
    /// Nothing declared <paramref name="id"/>, it was declared as a whole number, or
    /// <paramref name="option"/> is not one of its options. A refused set changes nothing.
    /// </exception>
    public SettingEffect SetChoice(NamespacedId id, string option)
    {
        var slot = Declared(id, SettingKind.Choice);
        var refusal = TrySetChoice(slot, option);
        if (refusal is not null)
        {
            throw new ArgumentException(refusal, nameof(option));
        }

        _changed = true;
        return slot.Effect;
    }

    /// <summary>
    /// Puts a setting back to the default it was declared with, and says when that reaches whoever reads it.
    /// The next save writes the default out, which is what leaves the reset in force at the next start.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <returns>When the default reaches whoever declared it.</returns>
    /// <exception cref="ArgumentException">Nothing declared <paramref name="id"/>.</exception>
    public SettingEffect Reset(NamespacedId id)
    {
        if (!_declared.TryGetValue(id, out var slot))
        {
            throw new ArgumentException($"Setting '{id}' was never declared.", nameof(id));
        }

        _values[slot.Row] = slot.Default;
        _changed = true;
        return slot.Effect;
    }

    /// <summary>
    /// Every setting the engine, the game and each loaded mod has declared, with what it stands at now,
    /// sorted by ID. Sorted rather than in declaration order so that one run's listing reads the same as
    /// another's whatever order the packs loaded in, which is what an agent compares two runs by
    /// (work/window-settings/goal.md, *Agents can see and set them*). A setting the file holds for a mod that
    /// is not loaded is not here: nothing has declared it, so there is nothing to say about it.
    /// </summary>
    public ImmutableArray<DeclaredSetting> List() =>
        [.. _rows.OrderBy(static slot => slot.Id).Select(slot => new DeclaredSetting(slot, _values[slot.Row]))];

    /// <summary>
    /// Records that the player has moved <paramref name="action"/> onto <paramref name="key"/>, over every
    /// key a pack bound it to. <see cref="InputBindings.Rebind"/> is how a game reaches this, because the
    /// binding table is what has to be rebuilt for the change to act.
    /// </summary>
    internal void Rebind(NamespacedId action, Key key)
    {
        MoveActionOnto(action, key);
        _changed = true;
    }

    /// <summary>
    /// Records a key the file already held, without marking the registry changed: reading a file is not a
    /// player's doing, so a run that starts and changes nothing writes nothing, as it does for a value
    /// (<see cref="TrySetWhole"/>).
    /// </summary>
    internal void MoveActionOnto(NamespacedId action, Key key) => _reboundKeys[action] = key;

    /// <summary>
    /// Forgets the player's key for <paramref name="action"/>, so the packs' own bindings for it act again,
    /// and says whether there was one to forget. The next save writes the file without it, which is what
    /// leaves the reset in force at the next start.
    /// </summary>
    internal bool ForgetTheReboundKey(NamespacedId action)
    {
        if (!_reboundKeys.Remove(action))
        {
            return false;
        }

        _changed = true;
        return true;
    }

    /// <summary>The key the player moved <paramref name="action"/> onto, or false where they moved none.</summary>
    internal bool TryReboundKey(NamespacedId action, out Key key) => _reboundKeys.TryGetValue(action, out key);

    /// <summary>
    /// Every action the player has moved onto a key of their own, sorted by action, which is the order the
    /// file is written in: one run's choices come out the same way every time.
    /// </summary>
    internal IEnumerable<KeyValuePair<NamespacedId, Key>> ReboundKeys =>
        _reboundKeys.OrderBy(static rebound => rebound.Key);

    /// <summary>
    /// What the player's settings file does with a setting the moment it is declared: a value the file was
    /// holding for that ID goes into the setting there and then. A mod's saved value is therefore in force in
    /// the run that declares it, whenever in the load that happens, and the file never writes the same ID
    /// twice (work/window-settings/goal.md, *A missing mod's settings are kept*).
    /// </summary>
    internal Action<SettingSlot>? WhenOneIsDeclared { get; set; }

    /// <summary>What the setting in <paramref name="row"/> stands at: a whole setting's number, a choice's
    /// option index. The read a frame makes.</summary>
    internal long ValueAt(int row) => _values[row];

    /// <summary>How many settings have been declared: the rows a save writes.</summary>
    internal int Count => _values.Count;

    /// <summary>What was declared for the setting in <paramref name="row"/>, in declaration order.</summary>
    internal SettingSlot SlotAt(int row) => _rows[row];

    /// <summary>What was declared for <paramref name="id"/>, or false where nothing declared it.</summary>
    internal bool TryFind(NamespacedId id, out SettingSlot slot) => _declared.TryGetValue(id, out slot!);

    /// <summary>
    /// Whether a set has changed a value since the last time this was asked, and takes the change with it: a
    /// save asks once, so the sets made before it are written together and nothing is written twice.
    /// </summary>
    internal bool TakeAnyChange()
    {
        var changed = _changed;
        _changed = false;
        return changed;
    }

    /// <summary>
    /// Sets a whole setting's value, or says why it cannot take it. The one place the range is checked, so a
    /// value from the file and a value from the API are refused in the same words.
    /// </summary>
    internal string? TrySetWhole(SettingSlot slot, long value)
    {
        if (value < slot.Minimum || value > slot.Maximum)
        {
            return $"Setting '{slot.Id}' was set to {value}, outside its range {slot.Minimum} to "
                + $"{slot.Maximum}.";
        }

        _values[slot.Row] = value;
        return null;
    }

    /// <summary>Sets a choice setting to one of its options, or says why that is not one of them.</summary>
    internal string? TrySetChoice(SettingSlot slot, string option)
    {
        var chosen = slot.Options.IndexOf(option);
        if (chosen < 0)
        {
            return $"Setting '{slot.Id}' was set to '{option}', which is not one of its options "
                + $"({string.Join(", ", slot.Options)}).";
        }

        _values[slot.Row] = chosen;
        return null;
    }

    private SettingSlot Add(
        NamespacedId id,
        SettingKind kind,
        SettingEffect effect,
        long minimum,
        long maximum,
        long @default,
        ImmutableArray<string> options)
    {
        var slot = new SettingSlot
        {
            Id = id,
            Kind = kind,
            Effect = effect,
            Minimum = minimum,
            Maximum = maximum,
            Default = @default,
            Options = options,
            Row = _values.Count,
        };
        _values.Add(@default);
        _rows.Add(slot);
        _declared.Add(id, slot);
        WhenOneIsDeclared?.Invoke(slot);
        return slot;
    }

    private void RefuseASecondDeclaration(NamespacedId id)
    {
        if (_declared.TryGetValue(id, out var already))
        {
            throw new ArgumentException(
                $"Setting '{id}' is already declared, as a {Named(already.Kind)}: one ID is one setting.",
                nameof(id));
        }
    }

    private SettingSlot Declared(NamespacedId id, SettingKind kind)
    {
        if (!_declared.TryGetValue(id, out var slot))
        {
            throw new ArgumentException($"Setting '{id}' was never declared.", nameof(id));
        }

        if (slot.Kind != kind)
        {
            throw new ArgumentException(
                $"Setting '{id}' is a {Named(slot.Kind)} and cannot be set as a {Named(kind)}.", nameof(id));
        }

        return slot;
    }

    // What a refusal calls each kind, in the words a player and an agent read rather than the enum's.
    private static string Named(SettingKind kind) =>
        kind == SettingKind.Whole ? "whole number" : "choice";
}
