// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// A whole-number player setting as whoever declared it holds it: what
/// <see cref="PlayerSettings.DeclareWhole"/> hands back, which the declarer gives to the code that reads the
/// value. A set through <see cref="PlayerSettings.SetWhole"/> reaches it at once, so a reader never asks the
/// registry again.
/// </summary>
public sealed class WholeSetting
{
    private readonly SettingSlot _slot;
    private readonly PlayerSettings _settings;

    internal WholeSetting(SettingSlot slot, PlayerSettings settings)
    {
        _slot = slot;
        _settings = settings;
    }

    /// <summary>The setting's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id => _slot.Id;

    /// <summary>The lowest value a set may give it.</summary>
    public long Minimum => _slot.Minimum;

    /// <summary>The highest value a set may give it.</summary>
    public long Maximum => _slot.Maximum;

    /// <summary>What it stands at until a set, and what a reset returns it to.</summary>
    public long Default => _slot.Default;

    /// <summary>When a set to it reaches this reader: at once, or at the next start.</summary>
    public SettingEffect Effect => _slot.Effect;

    /// <summary>What the player has it set to now. Reading it costs nothing on a frame.</summary>
    public long Value => _settings.ValueAt(_slot.Row);
}
