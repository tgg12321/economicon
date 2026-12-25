// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// What a control client can ask a served run about the player's settings: list them, read one, change one
/// and put one back to its default. They answer out of the same registry and in the same JSON
/// <c>econ settings</c> uses, so an agent driving a run sees what it would see from the command line
/// (work/window-settings/goal.md, *Agents can see and set them*).
/// </summary>
/// <remarks>
/// A served run has no window, so it declares the engine's settings a window is not needed for and no
/// display. It has no player either: a change lasts as long as the serve and reaches no file, which is what
/// <c>econ settings</c> over a player's folder is for.
/// </remarks>
internal sealed partial class ServedWorld
{
    private readonly PlayerSettings _playerSettings = TheSettingsOfARunWithNoScreen();

    private void Settings(in ControlRequest _, Utf8JsonWriter result)
    {
        var listed = _playerSettings.List();
        JsonSerializer.Serialize(
            result,
            new SettingListing(Folder: null, listed.Length, [.. listed.Select(SettingPrinted.Of)]),
            EconJsonContext.Default.SettingListing);
    }

    private void ReadASetting(in ControlRequest request, Utf8JsonWriter result) =>
        WriteTheSetting(result, TheSettingAskedFor(request));

    private void SetASetting(in ControlRequest request, Utf8JsonWriter result)
    {
        var setting = TheSettingAskedFor(request);
        var value = ControlArguments.Text(request, ServedMethods.SettingValueToSet);
        if (!WhatWasDeclared.TrySet(_playerSettings, setting, value, out _, out var refusal))
        {
            throw new InvalidOperationException(refusal);
        }

        WriteTheSetting(result, WhatWasDeclared.TheSetting(_playerSettings, setting.Id)!);
    }

    private void ResetASetting(in ControlRequest request, Utf8JsonWriter result)
    {
        var setting = TheSettingAskedFor(request);
        _ = _playerSettings.Reset(setting.Id);
        WriteTheSetting(result, WhatWasDeclared.TheSetting(_playerSettings, setting.Id)!);
    }

    private static PlayerSettings TheSettingsOfARunWithNoScreen()
    {
        var settings = new PlayerSettings();
        EngineSettings.DeclareWhereThereIsNoScreen(settings);
        return settings;
    }

    private static void WriteTheSetting(Utf8JsonWriter result, DeclaredSetting setting) =>
        JsonSerializer.Serialize(
            result,
            new SettingAnswer(Folder: null, SettingPrinted.Of(setting), Saved: false),
            EconJsonContext.Default.SettingAnswer);

    // The setting the request names, or the refusal a client that named something else reads. A request is
    // external data, so an ID that is no ID at all is refused before anything is looked up.
    private DeclaredSetting TheSettingAskedFor(in ControlRequest request)
    {
        var named = ControlArguments.Text(request, ServedMethods.SettingToWorkOn);
        if (NamespacedId.ReasonItIsNotAnId(named) is string malformed)
        {
            throw new InvalidOperationException($"'{named}' is not the name of a setting: {malformed}");
        }

        var id = new NamespacedId(named);
        return WhatWasDeclared.TheSetting(_playerSettings, id)
            ?? throw new InvalidOperationException(WhatWasDeclared.NothingDeclaresIt(_playerSettings, id));
    }
}
