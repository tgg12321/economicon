// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Platform;

namespace Economicon.Cli;

/// <summary>
/// The player settings a run has declared, looked up and changed by the string ID an outside call names them
/// by. <c>econ settings</c> and the control API's settings methods both go through this, so the same ID and
/// the same value are refused in the same words whichever of the two asked
/// (work/window-settings/goal.md, *Agents can see and set them*).
/// </summary>
internal static class WhatWasDeclared
{
    /// <summary>How many settings a refusal names before it says how many more there are.</summary>
    private const int MostNamedInARefusal = 20;

    /// <summary>
    /// The setting <paramref name="id"/> as it stands, or null where nothing in this run declared one by
    /// that ID.
    /// </summary>
    public static DeclaredSetting? TheSetting(PlayerSettings settings, NamespacedId id) =>
        settings.List().FirstOrDefault(setting => setting.Id == id);

    /// <summary>What a call naming a setting nothing declared is told: which one it asked for and what there is.</summary>
    public static string NothingDeclaresIt(PlayerSettings settings, NamespacedId id) =>
        $"'{id}' is no setting of this run: it has {TheOnesThereAre(settings)}.";

    /// <summary>
    /// Sets <paramref name="setting"/> from the text a command line or a request carried, and says when the
    /// change reaches whoever declared it. A value the setting cannot take is refused and changes nothing.
    /// </summary>
    /// <param name="settings">The registry the setting was declared in.</param>
    /// <param name="setting">The setting to change, found with <see cref="TheSetting"/>.</param>
    /// <param name="value">A whole setting's number, or a choice's option as it was declared.</param>
    /// <param name="effect">When the change acts, where there was one.</param>
    /// <param name="refusal">Why the setting cannot take it, where it cannot.</param>
    public static bool TrySet(
        PlayerSettings settings,
        DeclaredSetting setting,
        string value,
        out SettingEffect effect,
        out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(setting);

        effect = default;
        refusal = null;
        var whole = 0L;
        if (setting.Kind == SettingKind.Whole
            && !long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out whole))
        {
            refusal = $"Setting '{setting.Id}' is a whole number, but '{value}' is not one.";
            return false;
        }

        // The registry is where a range and an option list are checked, so one wording answers a value from a
        // command line, a control request and the player's own file (PlayerSettings.TrySetWhole). Its refusal
        // arrives as the exception its public API documents, and this is the boundary that turns one into an
        // answer.
        try
        {
            effect = setting.Kind == SettingKind.Whole
                ? settings.SetWhole(setting.Id, whole)
                : settings.SetChoice(setting.Id, value);
            return true;
        }
        catch (ArgumentException cannotTakeIt)
        {
            refusal = WithoutTheParameterName(cannotTakeIt);
            return false;
        }
    }

    // The refusal the registry wrote, without the clause .NET's own ArgumentException.Message appends for
    // the argument it was thrown on: a command line and a control request name the value their own way, and
    // whoever reads the answer never saw a parameter.
    private static string WithoutTheParameterName(ArgumentException refused) =>
        refused.ParamName is { } parameter
            ? refused.Message.Replace($" (Parameter '{parameter}')", "", StringComparison.Ordinal)
            : refused.Message;

    // Bounded, as every list a verb prints is (.claude/rules/visibility.md): a run with many settings names
    // a page of them and says how many there are in all.
    private static string TheOnesThereAre(PlayerSettings settings)
    {
        var declared = settings.List();
        var named = string.Join(", ", declared.Take(MostNamedInARefusal).Select(static setting => setting.Id));
        return declared.Length <= MostNamedInARefusal
            ? named
            : FormattableString.Invariant(
                $"{named} and {declared.Length - MostNamedInARefusal} more of {declared.Length}");
    }
}
