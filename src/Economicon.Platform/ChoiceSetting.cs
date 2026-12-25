// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// A player setting that stands at one of a declared list of options, as whoever declared it holds it: what
/// <see cref="PlayerSettings.DeclareChoice"/> hands back. The value is the chosen option's place in the list,
/// so reading it on a frame compares no text.
/// </summary>
public sealed class ChoiceSetting
{
    private readonly SettingSlot _slot;
    private readonly PlayerSettings _settings;

    internal ChoiceSetting(SettingSlot slot, PlayerSettings settings)
    {
        _slot = slot;
        _settings = settings;
    }

    /// <summary>The setting's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id => _slot.Id;

    /// <summary>The options it may stand at, in the order they were declared.</summary>
    public ImmutableArray<string> Options => _slot.Options;

    /// <summary>What it stands at until a set, and what a reset returns it to.</summary>
    public string Default => _slot.Options[(int)_slot.Default];

    /// <summary>When a set to it reaches this reader: at once, or at the next start.</summary>
    public SettingEffect Effect => _slot.Effect;

    /// <summary>Which option the player has it set to now. Reading it costs nothing on a frame.</summary>
    public string Chosen => _slot.Options[ChosenIndex];

    /// <summary>
    /// Where the chosen option stands in <see cref="Options"/>, which is the value itself: what a reader on
    /// a frame compares, having no text to compare.
    /// </summary>
    public int ChosenIndex => (int)_settings.ValueAt(_slot.Row);
}
