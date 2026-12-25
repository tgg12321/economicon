// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// One player setting as a listing shows it: what it was declared as and what it stands at now. This is how
/// an agent and a settings screen see a setting they did not declare themselves, so it carries a choice's
/// options and its chosen text as well as the numbers a declarer reads
/// (work/window-settings/goal.md, *Agents can see and set them*).
/// </summary>
/// <remarks>
/// A listing is a player's doing or an agent's, never a frame's: whoever declared a setting reads its value
/// through the <see cref="WholeSetting"/> or <see cref="ChoiceSetting"/> it was handed, which costs nothing.
/// </remarks>
public sealed class DeclaredSetting
{
    internal DeclaredSetting(SettingSlot slot, long value)
    {
        Id = slot.Id;
        Kind = slot.Kind;
        Effect = slot.Effect;
        Minimum = slot.Minimum;
        Maximum = slot.Maximum;
        Default = slot.Default;
        Options = slot.Options;
        Value = value;
    }

    /// <summary>The setting's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>Whether it holds a whole number or one of a list of options.</summary>
    public SettingKind Kind { get; }

    /// <summary>When a set to it reaches whoever declared it.</summary>
    public SettingEffect Effect { get; }

    /// <summary>The lowest value a set may give it: 0 for a choice, its first option.</summary>
    public long Minimum { get; }

    /// <summary>The highest value a set may give it: the last option's index for a choice.</summary>
    public long Maximum { get; }

    /// <summary>What it stands at until a set, and what a reset returns it to.</summary>
    public long Default { get; }

    /// <summary>What it stands at now: a whole setting's number, a choice's chosen option index.</summary>
    public long Value { get; }

    /// <summary>A choice's options in the order they were declared; empty for a whole setting.</summary>
    public ImmutableArray<string> Options { get; }

    /// <summary>The option a choice stands at, as it was declared; null for a whole setting.</summary>
    public string? ChosenOption => Kind == SettingKind.Choice ? Options[(int)Value] : null;

    /// <summary>The option a choice stands at until a set; null for a whole setting.</summary>
    public string? DefaultOption => Kind == SettingKind.Choice ? Options[(int)Default] : null;
}
