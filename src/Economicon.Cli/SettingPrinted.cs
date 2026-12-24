// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Platform;

namespace Economicon.Cli;

/// <summary>
/// One player setting as <c>econ settings</c> and the control API answer it: everything it was declared with
/// and what it stands at now, so an agent can decide what to set it to without reading any code
/// (.claude/rules/visibility.md).
/// </summary>
/// <param name="Id">The setting's stable identity, <c>pack:name</c>.</param>
/// <param name="Kind">Whether it holds a whole number or one of a list of options.</param>
/// <param name="TakesEffect">When a change to it reaches whoever declared it.</param>
/// <param name="Value">What it stands at: a whole setting's number, a choice's chosen option index.</param>
/// <param name="Default">What a reset returns it to.</param>
/// <param name="Minimum">The lowest value a set may give it: 0 for a choice.</param>
/// <param name="Maximum">The highest value a set may give it: the last option's index for a choice.</param>
/// <param name="Options">A choice's options as they were declared; empty for a whole setting.</param>
/// <param name="ChosenOption">The option a choice stands at; null for a whole setting.</param>
/// <param name="DefaultOption">The option a choice returns to on a reset; null for a whole setting.</param>
internal sealed record SettingPrinted(
    string Id,
    SettingKind Kind,
    SettingEffect TakesEffect,
    long Value,
    long Default,
    long Minimum,
    long Maximum,
    IReadOnlyList<string> Options,
    string? ChosenOption,
    string? DefaultOption)
{
    public static SettingPrinted Of(DeclaredSetting setting) =>
        new(
            setting.Id.ToString(),
            setting.Kind,
            setting.Effect,
            setting.Value,
            setting.Default,
            setting.Minimum,
            setting.Maximum,
            setting.Options,
            setting.ChosenOption,
            setting.DefaultOption);

    /// <summary>The one line a person reads: what it stands at, what it may hold, and when a change acts.</summary>
    public string AsText() =>
        $"{Id}: {ChosenOption ?? AsNumber(Value)} ({WhatItMayHold}, default {DefaultOption ?? AsNumber(Default)}, "
        + $"in force {WhenAChangeActs})";

    private string WhatItMayHold => Kind == SettingKind.Choice
        ? $"one of {string.Join(", ", Options)}"
        : FormattableString.Invariant($"a whole number from {Minimum} to {Maximum}");

    private string WhenAChangeActs =>
        TakesEffect == SettingEffect.AtOnce ? "at once" : "at the next start";

    private static string AsNumber(long value) => value.ToString(CultureInfo.InvariantCulture);
}
