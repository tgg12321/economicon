// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Which key navigates the interface and which key edits a field is pack data and nothing else (goal.md of
/// m5-keyboard-text-entry, *Approach*, "Default keys"): a player or a mod moves one by patching the pack, so
/// no file the engine ships may map one of these actions to a key in code and leave the pack unable to move
/// it. The actions and the keys are read off the pack rather than listed here, so an action added later is
/// scanned the day it is written.
/// </summary>
public partial class InterfaceKeysStayInThePackTests
{
    /// <summary>The folder the engine's navigation pack is committed in, from the root of the repo.</summary>
    private const string ThePacksFolder = "packs/economicon.ui";

    [Test]
    public void TheInterfacePack_IsOnDiskAndBindsEveryKeyItsActionsNeed()
    {
        // Without this the scan below could pass by finding nothing to look for: a moved or renamed pack
        // would leave it reading an empty list of actions out of an empty list of defs.
        Assert.That(TheNavigationBindings(), Is.EquivalentTo(WhatTheNavigationPackBinds));
    }

    /// <summary>Each action of the pack with the key it is on, which the scan above reads off disk.</summary>
    private static readonly string[] WhatTheNavigationPackBinds =
    [
        "economicon.ui:extend-left Left",
        "economicon.ui:extend-right Right",
        "economicon.ui:extend-to-the-first Home",
        "economicon.ui:extend-to-the-last End",
        "economicon.ui:move-word-left Left",
        "economicon.ui:move-word-right Right",
        "economicon.ui:extend-word-left Left",
        "economicon.ui:extend-word-right Right",
        "economicon.ui:delete-back Backspace",
        "economicon.ui:delete-forward Delete",
        "economicon.ui:select-all A",
        "economicon.ui:copy C",
        "economicon.ui:cut X",
        "economicon.ui:paste V",
        "economicon.ui:focus-the-next Tab",
        "economicon.ui:focus-the-previous Tab",
        "economicon.ui:move-up Up",
        "economicon.ui:move-down Down",
        "economicon.ui:move-left Left",
        "economicon.ui:move-right Right",
        "economicon.ui:move-to-the-first Home",
        "economicon.ui:move-to-the-last End",
        "economicon.ui:move-up-a-page PageUp",
        "economicon.ui:move-down-a-page PageDown",
        "economicon.ui:activate Return",
        "economicon.ui:activate KeypadEnter",
        "economicon.ui:activate Space",
        "economicon.ui:cancel Escape",
    ];

    /// <summary>
    /// The rule itself: a file that names one of the navigation actions may not also name a key. A file that
    /// names a key and no navigation action is left alone, because the keyboard's own enum and the scenarios
    /// that press a key for a measurement are naming the machine and not a binding.
    /// </summary>
    [Test]
    public void NoFileTheEngineShips_NamesAnInterfaceActionAndAKeyTogether()
    {
        var actions = TheNavigationActions();

        var found = new List<string>();
        foreach (var file in EngineSourceFiles())
        {
            var text = File.ReadAllText(Path.Combine(Worktree.Root, file));
            var named = actions.Where(action => text.Contains(action, StringComparison.Ordinal)).ToArray();
            found.AddRange(
                from key in AKeyOfTheKeyboard().Matches(text).Select(match => match.Value).Distinct(StringComparer.Ordinal)
                from action in named
                select $"{file} names '{action}' and {key}");
        }

        Assert.That(found, Is.Empty);
    }

    /// <summary>
    /// The other half of the rule: the pack and the interface name the same actions. An action the pack
    /// binds that the interface knows nothing about would be a key that does nothing, and an action the
    /// interface navigates or edits by that no binding names would be a move no key can make. The plain
    /// arrows, Home and End reach a field as the navigation moves of the same name, so the editing set has
    /// no bindings of its own for them.
    /// </summary>
    [Test]
    public void TheActionsTheInterfacePackBinds_AreTheOnesTheInterfaceNavigatesAndEditsBy()
    {
        var navigatedBy = Enum.GetValues<NavigationAction>()
            .Select(action => NavigationActions.IdOf(action).ToString());
        var editedBy = Enum.GetValues<EditAction>().Select(action => EditActions.IdOf(action).ToString());

        Assert.That(TheNavigationActions(), Is.EquivalentTo(navigatedBy.Concat(editedBy)));
    }

    /// <summary>Every C# file of the engine, which is everything under <c>src/</c> but its build output.</summary>
    private static IEnumerable<string> EngineSourceFiles() =>
        Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Select(RepoPathOf)
            .Where(static path => !path.Contains("/bin/", StringComparison.Ordinal)
                && !path.Contains("/obj/", StringComparison.Ordinal));

    /// <summary>Each binding of the pack as its action and the key it is on, for the test above to read.</summary>
    private static string[] TheNavigationBindings() =>
        [.. TheNavigationDefs().Select(def =>
            $"{def.GetProperty("action").GetString()} {def.GetProperty("input").GetString()}")];

    /// <summary>The actions the pack binds, each named once however many keys are on it.</summary>
    private static string[] TheNavigationActions() =>
        [.. TheNavigationDefs()
            .Select(def => def.GetProperty("action").GetString()!)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    private static JsonElement[] TheNavigationDefs()
    {
        var defs = new List<JsonElement>();
        foreach (var file in Directory.EnumerateFiles(
            Path.Combine(Worktree.Root, ThePacksFolder, "defs"), "*.json", SearchOption.AllDirectories))
        {
            // The same JSON the engine's own loader takes: a def file may hold comments, and these do.
            using var read = JsonDocument.Parse(
                File.ReadAllText(file),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
            defs.AddRange(read.RootElement.EnumerateArray().Select(def => def.Clone()));
        }

        return [.. defs];
    }

    // A member of the keyboard's own enum as C# names it, which is how a file would bind a key in code.
    [GeneratedRegex(@"\bKey\.[A-Z]\w*", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AKeyOfTheKeyboard();

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}
