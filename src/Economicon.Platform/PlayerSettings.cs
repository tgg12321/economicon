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
    private readonly List<long> _values = [];

    /// <summary>
    /// Declares a whole-number setting: a display to open on, an interface scale, a volume. The declarer
    /// keeps what it gets back and reads the value through it.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <param name="minimum">The lowest value a set may give it.</param>
    /// <param name="maximum">The highest value a set may give it.</param>
    /// <param name="default">What it stands at until a set, and what a reset returns it to.</param>
    /// <exception cref="ArgumentException">
    /// Something already declared <paramref name="id"/>, <paramref name="maximum"/> is below
    /// <paramref name="minimum"/>, or <paramref name="default"/> is outside the range.
    /// </exception>
    public WholeSetting DeclareWhole(NamespacedId id, long minimum, long maximum, long @default)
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

        return new WholeSetting(Add(id, SettingKind.Whole, minimum, maximum, @default, []), this);
    }

    /// <summary>
    /// Declares a setting that stands at one of <paramref name="options"/>: a window mode, a language. The
    /// options are written as they are, so they are the names the saved file and every command use.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <param name="options">What it may stand at, in the order a screen shows them.</param>
    /// <param name="default">Which option it stands at until a set.</param>
    /// <exception cref="ArgumentException">
    /// Something already declared <paramref name="id"/>, <paramref name="options"/> is empty, or
    /// <paramref name="default"/> is not one of them.
    /// </exception>
    public ChoiceSetting DeclareChoice(NamespacedId id, ImmutableArray<string> options, string @default)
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

        var slot = Add(id, SettingKind.Choice, 0, options.Length - 1, chosen, options);
        return new ChoiceSetting(slot, this);
    }

    /// <summary>
    /// Sets a whole-number setting. Whoever declared it sees the new value at once, with no restart.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <param name="value">What to set it to, within the range it was declared with.</param>
    /// <exception cref="ArgumentException">
    /// Nothing declared <paramref name="id"/>, it was declared as a choice, or <paramref name="value"/> is
    /// outside its range. A refused set changes nothing.
    /// </exception>
    public void SetWhole(NamespacedId id, long value)
    {
        var slot = Declared(id, SettingKind.Whole);
        if (value < slot.Minimum || value > slot.Maximum)
        {
            throw new ArgumentException(
                $"Setting '{id}' was set to {value}, outside its range {slot.Minimum} to {slot.Maximum}.",
                nameof(value));
        }

        _values[slot.Row] = value;
    }

    /// <summary>
    /// Sets a choice setting to one of its options. Whoever declared it sees the new value at once, with no
    /// restart.
    /// </summary>
    /// <param name="id">The setting's stable identity, <c>pack:name</c>.</param>
    /// <param name="option">Which option to set it to, as it was declared.</param>
    /// <exception cref="ArgumentException">
    /// Nothing declared <paramref name="id"/>, it was declared as a whole number, or
    /// <paramref name="option"/> is not one of its options. A refused set changes nothing.
    /// </exception>
    public void SetChoice(NamespacedId id, string option)
    {
        var slot = Declared(id, SettingKind.Choice);
        var chosen = slot.Options.IndexOf(option);
        if (chosen < 0)
        {
            throw new ArgumentException(
                $"Setting '{id}' was set to '{option}', which is not one of its options "
                + $"({string.Join(", ", slot.Options)}).",
                nameof(option));
        }

        _values[slot.Row] = chosen;
    }

    /// <summary>What the setting in <paramref name="row"/> stands at: a whole setting's number, a choice's
    /// option index. The read a frame makes.</summary>
    internal long ValueAt(int row) => _values[row];

    private SettingSlot Add(
        NamespacedId id,
        SettingKind kind,
        long minimum,
        long maximum,
        long @default,
        ImmutableArray<string> options)
    {
        var slot = new SettingSlot
        {
            Id = id,
            Kind = kind,
            Minimum = minimum,
            Maximum = maximum,
            Default = @default,
            Options = options,
            Row = _values.Count,
        };
        _values.Add(@default);
        _declared.Add(id, slot);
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
