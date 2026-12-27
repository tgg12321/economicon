// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Platform;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ settings</c>: lists the player settings this binary declares, reads one, changes one and
/// puts one back to its default, over the player's own file. It has no window, so it declares the engine's
/// settings a window is not needed for (<see cref="EngineSettings.WhereThereIsNoScreen"/>) and the player's
/// choice of graphics driver, which needs no device to read (<see cref="GpuDriverSetting"/>); a setting
/// the file holds that nothing here declares - the display a run with a screen chose, a mod's - is left as it
/// stands and written back untouched.
/// </summary>
internal static class SettingsCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        if (SettingsOptions.Parse(options) is not { } asked)
        {
            error.WriteLine($"Usage: {Verbs.Settings.Usage}. Got: econ settings {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        var settings = new PlayerSettings();
        _ = EngineSettings.WhereThereIsNoScreen(settings);

        // Declared here rather than by the screenless engine settings: a game declares it before it has a host
        // at all, because the driver is taken when the GPU device is created (GpuDriverSetting). This verb
        // needs no device to list it, which is what lets an agent or a player whose picture never came up
        // choose a driver.
        _ = GpuDriverSetting.Declare(settings, TheDriversThisSystemOffers());

        // The file is read by opening it, so a list and a read answer what the player has, not the defaults.
        try
        {
            using var file = new SettingsFile(asked.Folder, settings);
            return Answer(asked, settings, file, output, error);
        }
        catch (IOException unwritable)
        {
            error.WriteLine($"The settings in '{asked.Folder.Path}' could not be written: {unwritable.Message}");
            return ExitCode.EngineError;
        }
        catch (UnauthorizedAccessException unwritable)
        {
            error.WriteLine($"The settings in '{asked.Folder.Path}' could not be written: {unwritable.Message}");
            return ExitCode.EngineError;
        }
    }

    // Only SDL can name the GPU drivers, and this verb runs where SDL will not load at all: on such a machine
    // nothing can name one, so the choice stands alone at the system's own pick and every other setting still
    // answers (Economicon.Cli.WithoutSdl.Tests).
    private static ImmutableArray<string> TheDriversThisSystemOffers()
    {
        try
        {
            return App.GpuDrivers;
        }
        catch (DllNotFoundException)
        {
            return [];
        }
    }

    private static int Answer(
        SettingsOptions asked, PlayerSettings settings, SettingsFile file, TextWriter output, TextWriter error)
    {
        if (asked.Asked == SettingsVerb.List)
        {
            var listed = settings.List();
            return Written(
                asked,
                output,
                new SettingListing(
                    asked.Folder.Path, listed.Length, [.. listed.Select(SettingPrinted.Of)]),
                EconJsonContext.Default.SettingListing,
                static listing => listing.AsText());
        }

        var id = asked.Id!.Value;
        if (WhatWasDeclared.TheSetting(settings, id) is not { } setting)
        {
            error.WriteLine(WhatWasDeclared.NothingDeclaresIt(settings, id));
            return ExitCode.NothingOfThatName;
        }

        if (asked.Asked == SettingsVerb.Read)
        {
            return OneSetting(asked, output, setting, saved: false);
        }

        if (asked.Asked == SettingsVerb.Set && !WhatWasDeclared.TrySet(settings, setting, asked.Value!, out _, out var refusal))
        {
            error.WriteLine(refusal);
            return ExitCode.UsageError;
        }

        if (asked.Asked == SettingsVerb.Reset)
        {
            _ = settings.Reset(id);
        }

        // Waited for here and nowhere else: a command line has nothing else to do, and the exit code has to
        // say whether what it was asked to change reached the disk.
        var saved = file.SaveAnyChange();
        if (saved)
        {
            file.WaitForTheSave();
        }

        return OneSetting(asked, output, WhatWasDeclared.TheSetting(settings, id)!, saved);
    }

    private static int OneSetting(
        SettingsOptions asked, TextWriter output, DeclaredSetting setting, bool saved) =>
        Written(
            asked,
            output,
            new SettingAnswer(asked.Folder.Path, SettingPrinted.Of(setting), saved),
            EconJsonContext.Default.SettingAnswer,
            static answer => answer.AsText());

    private static int Written<T>(
        SettingsOptions asked,
        TextWriter output,
        T answer,
        JsonTypeInfo<T> shape,
        Func<T, string> asText)
    {
        if (asked.Json)
        {
            JsonAnswer.Write(output, JsonSerializer.Serialize(answer, shape));
        }
        else
        {
            output.WriteLine(asText(answer));
        }

        return ExitCode.Ok;
    }
}
