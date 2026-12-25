// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// What a run reads out of the player's settings file at its start: the file's own shape first, then each
/// setting in it, so that one setting the build cannot read costs the others nothing
/// (work/window-settings/goal.md, *A bad file never stops the game*).
/// </summary>
public sealed partial class SettingsFile
{
    private void ReadWhatTheFileHolds()
    {
        if (!File.Exists(_path))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(_path));
            var faults = ApplyWhatCanBeRead(document.RootElement);
            if (faults > 0)
            {
                KeepTheFileAside();
            }
        }
        catch (JsonException damaged)
        {
            TheWholeFileIsBad(damaged.Message);
        }
        catch (IOException unreachable)
        {
            // Nothing can be kept aside either: a file that cannot be read cannot be copied.
            Say(unreachable.Message);
        }
        catch (UnauthorizedAccessException unreachable)
        {
            Say(unreachable.Message);
        }
    }

    // How many of the file's settings could not be read. A fault in the file's own shape is all of them.
    private int ApplyWhatCanBeRead(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            TheWholeFileIsBad("it does not hold a group of settings.");
            return 0;
        }

        if (!root.TryGetProperty("formatVersion", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out var writtenAt))
        {
            TheWholeFileIsBad("it does not say which format version it was written at.");
            return 0;
        }

        if (writtenAt != Format)
        {
            TheWholeFileIsBad(
                $"it was written at format version {writtenAt}, which this build does not read (it reads "
                + $"{Format}).");
            return 0;
        }

        if (!root.TryGetProperty("settings", out var settings) || settings.ValueKind != JsonValueKind.Object)
        {
            TheWholeFileIsBad("it holds no settings.");
            return 0;
        }

        var faults = 0;
        foreach (var entry in settings.EnumerateObject())
        {
            var refusal = ReasonTheSettingWasNotRead(entry);
            if (refusal is not null)
            {
                SayTheSettingWasNotRead(refusal);
                faults++;
            }
        }

        return faults + ReboundKeysThatCouldNotBeRead(root);
    }

    // The keys the player moved an action onto, which a file written before anybody rebound anything does
    // not hold at all. An action no loaded pack names is still taken: a mod that is not loaded this run may
    // name it the next (work/window-settings/goal.md, *A missing mod's settings are kept*).
    private int ReboundKeysThatCouldNotBeRead(JsonElement root)
    {
        if (!root.TryGetProperty(BindingsGroup, out var rebound))
        {
            return 0;
        }

        if (rebound.ValueKind != JsonValueKind.Object)
        {
            SayTheSettingWasNotRead("The keys the player moved an action onto are not a group of actions.");
            return 1;
        }

        var faults = 0;
        foreach (var entry in rebound.EnumerateObject())
        {
            var refusal = ReasonTheReboundKeyWasNotRead(entry);
            if (refusal is not null)
            {
                SayTheSettingWasNotRead(refusal);
                faults++;
            }
        }

        return faults;
    }

    private string? ReasonTheReboundKeyWasNotRead(JsonProperty entry)
    {
        if (NamespacedId.ReasonItIsNotAnId(entry.Name) is string malformed)
        {
            return $"'{entry.Name}' is not the name of an action: {malformed}";
        }

        if (entry.Value.ValueKind != JsonValueKind.String)
        {
            return $"The key action '{entry.Name}' was moved onto is {Described(entry.Value)} and not a key's name.";
        }

        var named = entry.Value.GetString()!;
        if (TheKeyNamed(named) is not { } key)
        {
            return $"Action '{entry.Name}' was moved onto '{named}', which is no key the engine names.";
        }

        _settings.MoveActionOnto(new NamespacedId(entry.Name), key);
        return null;
    }

    // Null where the setting was read and is now in force, or where nothing declared it, which is no fault
    // of the file's: a mod that is not loaded this run may declare it the next.
    private string? ReasonTheSettingWasNotRead(JsonProperty entry)
    {
        if (NamespacedId.ReasonItIsNotAnId(entry.Name) is string malformed)
        {
            return $"'{entry.Name}' is not the name of a setting: {malformed}";
        }

        if (!_settings.TryFind(new NamespacedId(entry.Name), out var slot))
        {
            if (KeptForWhateverDeclaresIt(entry.Value) is not { } kept)
            {
                return $"Setting '{entry.Name}' holds {Described(entry.Value)}, which is no setting's value.";
            }

            _notDeclaredYet[new NamespacedId(entry.Name)] = kept;
            SayNothingDeclaredIt(entry.Name);
            return null;
        }

        return slot.Kind == SettingKind.Whole
            ? ReadAWholeNumber(slot, entry.Value)
            : ReadAChoice(slot, entry.Value);
    }

    private string? ReadAWholeNumber(SettingSlot slot, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number))
        {
            return $"Setting '{slot.Id}' is a whole number, but the file holds {Described(value)}.";
        }

        return _settings.TrySetWhole(slot, number);
    }

    private string? ReadAChoice(SettingSlot slot, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return $"Setting '{slot.Id}' is a choice, but the file holds {Described(value)}.";
        }

        return _settings.TrySetChoice(slot, value.GetString()!);
    }

    // The key written under exactly that name, or null. The name is compared back, because parsing alone
    // would also take a number ("42") and several names joined by commas, neither of which a player pressed.
    private static Key? TheKeyNamed(string named) =>
        Enum.TryParse<Key>(named, out var key)
            && key != Key.Unknown
            && string.Equals(Enum.GetName(key), named, StringComparison.Ordinal)
            ? key
            : null;

    // The value as it stands in the file, for a setting nothing has declared yet: a number or an option, the
    // two a setting may hold. Null where it is neither, which no run could ever place.
    private static KeptValue? KeptForWhateverDeclaresIt(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number when value.TryGetInt64(out var number) => new KeptValue(number, null),
        JsonValueKind.String => new KeptValue(null, value.GetString()),
        _ => null,
    };

    // What the registry calls the moment a setting is declared: the value the file was holding for that ID
    // goes into it there and then, and is no longer held. Placing it as it is declared, rather than at some
    // later moment the game picks, is what keeps one ID to one entry in the file: whatever the registry
    // declares is written from the registry, and a value the player sets afterwards is not overwritten by
    // the one the file came in with (work/window-settings/plan.json, T10).
    private void PlaceWhatWasKeptFor(SettingSlot slot)
    {
        if (!_notDeclaredYet.Remove(slot.Id, out var kept))
        {
            return;
        }

        var refusal = NowThatItIsDeclared(slot, kept);
        if (refusal is not null)
        {
            SayTheSettingWasNotRead(refusal);
        }
    }

    // A value the file was holding put into the setting something has now declared. The kind is checked
    // again here, because the run that wrote the file may have declared the ID as the other kind.
    private string? NowThatItIsDeclared(SettingSlot slot, KeptValue kept)
    {
        if (kept.Number is { } number)
        {
            return slot.Kind == SettingKind.Whole
                ? _settings.TrySetWhole(slot, number)
                : $"Setting '{slot.Id}' is a choice, but the file holds the number {number}.";
        }

        return slot.Kind == SettingKind.Choice
            ? _settings.TrySetChoice(slot, kept.Option!)
            : $"Setting '{slot.Id}' is a whole number, but the file holds the text \"{kept.Option}\".";
    }

    private void KeepTheFileAside()
    {
        try
        {
            File.Copy(_path, _keptAside, overwrite: true);
        }
        catch (IOException failed)
        {
            SayItCouldNotBeKeptAside(failed.Message);
        }
        catch (UnauthorizedAccessException failed)
        {
            SayItCouldNotBeKeptAside(failed.Message);
        }
    }

    private void TheWholeFileIsBad(string why)
    {
        Say(why);
        KeepTheFileAside();
    }

    /// <summary>
    /// What the file holds for a setting nothing has declared yet: a number or an option, whichever it was
    /// written as. Kept until something declares the ID, and written back out until then.
    /// </summary>
    private readonly record struct KeptValue(long? Number, string? Option);

    // What a value in the file is, in the words the player's log reads rather than the format's.
    private static string Described(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => $"the text \"{value.GetString()}\"",
        JsonValueKind.Number => $"the number {value.GetRawText()}",
        _ => "a value of another kind",
    };
}
