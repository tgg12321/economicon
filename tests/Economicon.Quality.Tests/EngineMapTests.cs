// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The map of the engine, held to the engine: every part a game compiles against is on the page, the page
/// names no part the engine has dropped, every row says what the part is for and what shows it, and a reader
/// starting a game finds both the map and the guide from where he starts
/// (work/m7-new-game-guide/goal.md, *Done when*).
/// </summary>
public class EngineMapTests
{
    private const string Readme = "README.md";
    private const string TheGuidesFirstPage = "docs/guide/1-your-first-game.md";

    [Test]
    public void TheMap_AgainstTheEnginesProjects_NamesEveryPublicAssembly() =>
        Assert.That(
            EngineMap.PublicAssemblies().Except(
                EngineMap.Parts().Select(static part => part.Assembly),
                StringComparer.Ordinal),
            Is.Empty,
            $"{EngineMap.Page} lists no row for these, which declare a public API in src.");

    [Test]
    public void TheMap_AgainstTheEnginesProjects_NamesNoAssemblyTheEngineNoLongerHas() =>
        Assert.That(
            EngineMap.Parts().Select(static part => part.Assembly)
                .Except(EngineMap.PublicAssemblies(), StringComparer.Ordinal),
            Is.Empty,
            $"{EngineMap.Page} has a row for these, which no project of src declares a public API for.");

    [Test]
    public void EveryRowOfTheMap_SaysWhatThePartIsForWhereItIsUsedAndWhatShowsIt() =>
        Assert.That(
            EngineMap.Parts().Where(static part =>
                part.WhatItIsFor.Length == 0
                || part.WhereTheIdleGameUsesIt.Length == 0
                || part.WhatShowsIt.Length == 0),
            Is.Empty,
            $"A row of {EngineMap.Page} leaves one of its three columns empty.");

    [Test]
    [RequiresUnreferencedCode("Runs the econ built beside these tests to read the verbs it has.")]
    public void EveryCommandTheMapNames_IsAVerbThisEconHas()
    {
        var verbs = VerbsOfThisEcon();

        Assert.That(
            EngineMap.Parts().SelectMany(static part => CommandsNamedIn(part.WhatShowsIt))
                .Except(verbs, StringComparer.Ordinal),
            Is.Empty,
            $"{EngineMap.Page} names a command econ does not have. It has: {string.Join(", ", verbs)}.");
    }

    [Test]
    public void ThePartsTheMapSaysTheStarterReferences_AreThePartsItsTemplatesReference() =>
        Assert.That(
            EngineMap.PartsNamedUnder(EngineMap.TheStartersSection),
            Is.EqualTo(EngineMap.PartsTheStarterReferences()),
            $"\"{EngineMap.TheStartersSection}\" of {EngineMap.Page} is not what the starter's templates "
                + "reference, so a reader is told to expect a game he does not get.");

    [Test]
    public void TheGuidesFirstPage_LinksTheMap() =>
        Assert.That(
            File.ReadAllText(Path.Combine(Worktree.Root, TheGuidesFirstPage)),
            Does.Contain($"({Path.GetFileName(EngineMap.Page)})"),
            $"{TheGuidesFirstPage} does not link {EngineMap.Page}, so a reader starting a game never finds it.");

    [Test]
    public void TheEnginesReadme_LinksTheGuide() =>
        Assert.That(
            File.ReadAllText(Path.Combine(Worktree.Root, Readme)),
            Does.Contain($"({TheGuidesFirstPage})"),
            $"{Readme} does not link {TheGuidesFirstPage}, so somebody arriving at the engine never finds the guide.");

    // The verb of every "econ <verb>" the cell names, each once.
    private static IEnumerable<string> CommandsNamedIn(string whatShowsIt) =>
        whatShowsIt.Split("econ ", StringSplitOptions.RemoveEmptyEntries)
            .Skip(whatShowsIt.StartsWith("econ ", StringComparison.Ordinal) ? 0 : 1)
            .Select(static named => named.Split(' ', 2)[0].Trim('`', ',', '.', ')'))
            .Distinct(StringComparer.Ordinal);

    // What econ's own help says it can do: the one list the binary dispatches on (Economicon.Cli.Verbs).
    [RequiresUnreferencedCode("Runs the econ built beside these tests.")]
    private static string[] VerbsOfThisEcon()
    {
        var econ = new EconOfItsOwn();
        var help = new StringWriter();
        Assert.That(econ.Run(["help"], help, TextWriter.Null), Is.Zero, help.ToString());

        var line = help.ToString().Split('\n').Single(static said => said.StartsWith("Verbs: ", StringComparison.Ordinal));
        return [.. line["Verbs: ".Length..].TrimEnd('\r', '.', ' ').Split(", ")];
    }
}
