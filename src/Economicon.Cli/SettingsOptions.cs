// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;

namespace Economicon.Cli;

/// <summary>One <c>econ settings</c> command line, once it has been read and found to be one.</summary>
internal sealed record SettingsOptions
{
    /// <summary>What the call does to the settings: list them, read one, set one or reset one.</summary>
    public required SettingsVerb Asked { get; init; }

    /// <summary>The player's folder the settings are read out of and written back into.</summary>
    public required PlayerFolder Folder { get; init; }

    /// <summary>The setting <c>read</c>, <c>set</c> and <c>reset</c> work on; null for <c>list</c>.</summary>
    public NamespacedId? Id { get; init; }

    /// <summary>What <c>set</c> sets it to: a whole number, or a choice's option as it was declared.</summary>
    public string? Value { get; init; }

    public bool Json { get; init; }

    /// <summary>
    /// These options, or null where the command line is not one this verb understands. The folder is named
    /// exactly once, because one of the two ways of naming it is the player's own folder on this machine and
    /// the other is a folder of the caller's: a call that names neither, or both, has not said which it means.
    /// </summary>
    public static SettingsOptions? Parse(string[] options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options is not [var word, .. var rest] || TheVerb(word) is not { } asked)
        {
            return null;
        }

        string? folder = null;
        string? game = null;
        NamespacedId? id = null;
        string? value = null;
        var json = false;
        var left = rest.AsSpan();
        while (left.Length > 0)
        {
            switch (left)
            {
                case ["--json", ..] when !json:
                    json = true;
                    left = left[1..];
                    break;
                case ["--folder", var path, ..] when folder is null && !IsAnOption(path):
                    folder = path;
                    left = left[2..];
                    break;
                case ["--game", var given, ..] when game is null && !IsAnOption(given):
                    game = given;
                    left = left[2..];
                    break;
                case ["--id", var text, ..]
                    when id is null && NamespacedId.ReasonItIsNotAnId(text) is null:
                    id = new NamespacedId(text);
                    left = left[2..];
                    break;
                case ["--value", var set, ..] when value is null:
                    value = set;
                    left = left[2..];
                    break;
                default:
                    return null;
            }
        }

        return WhatItNeeds(asked, id, value) && TheFolder(folder, game) is { } where
            ? new SettingsOptions { Asked = asked, Folder = where, Id = id, Value = value, Json = json }
            : null;
    }

    /// <summary>The four things <c>econ settings</c> does, as its usage line writes them.</summary>
    internal static string TheThingsItDoes => "list|read|set|reset";

    // The word on the command line for each of the four, which is also what a served method is named after.
    private static SettingsVerb? TheVerb(string named) => named switch
    {
        "list" => SettingsVerb.List,
        "read" => SettingsVerb.Read,
        "set" => SettingsVerb.Set,
        "reset" => SettingsVerb.Reset,
        _ => null,
    };

    // A folder named exactly one of the two ways, or null. A game's name that is no plain name is refused by
    // PlayerFolder itself, and that refusal is this verb's usage error.
    private static PlayerFolder? TheFolder(string? folder, string? game)
    {
        if ((folder is null) == (game is null))
        {
            return null;
        }

        if (folder is not null)
        {
            return PlayerFolder.At(folder);
        }

        try
        {
            return PlayerFolder.ForGame(game!);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    // Which of the four needs a setting named and which needs a value: list works on all of them and names
    // none, and only a set has something to set.
    private static bool WhatItNeeds(SettingsVerb asked, NamespacedId? id, string? value) =>
        asked switch
        {
            SettingsVerb.List => id is null && value is null,
            SettingsVerb.Set => id is not null && value is not null,
            _ => id is not null && value is null,
        };

    private static bool IsAnOption(string argument) => argument.StartsWith("--", StringComparison.Ordinal);
}
