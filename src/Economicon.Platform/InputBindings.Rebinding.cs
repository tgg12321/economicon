// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// The keys the player moved an action onto: changing one, putting it back as the packs had it, and laying
/// the player's keys over the packs' own bindings to build what a frame walks. Nothing here runs on a frame
/// (work/window-settings/goal.md, *They survive a restart*).
/// </summary>
public sealed partial class InputBindings
{
    /// <summary>
    /// Moves <paramref name="action"/> onto <paramref name="key"/> for this player, over every key the
    /// packs bound it to, from the next frame resolved. Whatever else a pack bound the action to - a mouse
    /// button, a gamepad button - still acts: a player rebinds the key, not the whole action. The change is
    /// kept in the player's settings, so the next save writes it and the next start reads it back.
    /// </summary>
    /// <param name="action">The action to move, named <c>pack:name</c>.</param>
    /// <param name="key">The key it is to answer to, on its own with no modifier held.</param>
    /// <exception cref="InvalidOperationException">This table was made without the player's settings.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="key"/> is no key the engine names, which includes the one standing for a key it does
    /// not name.
    /// </exception>
    public void Rebind(NamespacedId action, Key key)
    {
        if (key == Key.Unknown || !Enum.IsDefined(key))
        {
            throw new ArgumentOutOfRangeException(
                nameof(key), key, "An action is moved onto a key the engine names, and not onto any other.");
        }

        TheirSettings.Rebind(action, key);
        LayThePlayersKeysOverThePacks();
    }

    /// <summary>
    /// Forgets the player's own key for <paramref name="action"/>, so the packs' bindings for it act again
    /// from the next frame resolved, and says whether there was one to forget. The next save writes the file
    /// without it, which is what leaves the reset in force at the next start.
    /// </summary>
    /// <param name="action">The action to put back as the packs declared it, named <c>pack:name</c>.</param>
    /// <exception cref="InvalidOperationException">This table was made without the player's settings.</exception>
    public bool ResetBinding(NamespacedId action)
    {
        if (!TheirSettings.ForgetTheReboundKey(action))
        {
            return false;
        }

        LayThePlayersKeysOverThePacks();
        return true;
    }

    private PlayerSettings TheirSettings => _player ?? throw new InvalidOperationException(
        "This binding table was made without the player's settings, so a rebinding has nowhere to be kept. "
        + "Hand the run's player settings to the constructor.");

    /// <summary>
    /// Builds what a frame walks out of the bindings the packs declared and the keys the player moved an
    /// action onto: for every action they moved, the packs' keys for it give way to the player's one key,
    /// and everything else the packs bound stays. Run when the content loads and again on each rebinding and
    /// reset, never on a frame.
    /// </summary>
    private void LayThePlayersKeysOverThePacks()
    {
        var bound = new List<Declared>(_asDeclared.Length);
        foreach (var declared in _asDeclared)
        {
            if (declared.Kind != BoundInput.Key
                || _player is null
                || !_player.TryReboundKey(declared.Action, out _))
            {
                bound.Add(declared);
            }
        }

        if (_player is not null)
        {
            foreach (var (action, key) in _player.ReboundKeys)
            {
                // Only an action a pack of this load bound: a key kept for a mod that is not loaded names
                // nothing to resolve against, and is left in the file for the run that loads it.
                if (Array.Exists(_asDeclared, declared => declared.Action == action))
                {
                    bound.Add(new Declared(action, BoundInput.Key, (int)key, KeyModifier.None));
                }
            }
        }

        _actions = [.. bound.Select(static binding => binding.Action).Distinct().Order()];
        _state = new Resolved[_actions.Length];
        _bindings =
        [
            .. bound.Select(binding => new Binding(
                Array.BinarySearch(_actions, binding.Action), binding.Kind, binding.Code, binding.Modifiers)),
        ];

        // The order a frame walks the bindings in: every binding on one input together, the one naming the
        // most modifiers first, so the longest match held is the first the walk meets. The declared order
        // of _bindings is left alone, because that is the order a pack wrote and what TryKey answers from.
        _byInput =
        [
            .. Enumerable.Range(0, _bindings.Length).OrderBy(at => _bindings[at].Kind)
                .ThenBy(at => _bindings[at].Code)
                .ThenByDescending(at => _bindings[at].ModifierCount)
                .ThenBy(at => at),
        ];
    }
}
