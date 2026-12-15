// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The pictures <c>econ bench --pictures &lt;folder&gt;</c> asks each scenario of a suite for: whether a run
/// can be asked at all, and the asking itself, once a scenario's pass has run
/// (<see cref="BenchmarkScenario.WritePictures"/>). A scene that drew writes the pages of its glyph atlas
/// there, so whoever reads the report can open them and see what it cached (goal.md, <c>Visibility</c>).
/// </summary>
internal static class ScenarioPictures
{
    // Why --pictures cannot be honoured as asked, or null when it can. Said before anything is measured, so a
    // run that cannot write its pictures costs nothing (goal.md, *Visibility*).
    public static string? WhatIsWrongWithAskingForThem(BenchOptions asked)
    {
        if (asked.PicturesFolder is not { } folder)
        {
            return null;
        }

        // Against another build, each build measures the suite in a process of its own (BenchComparison), so
        // both passes would write their pictures into the one folder with nothing to tell them apart.
        if (asked.Against is { } otherBuild)
        {
            return $"econ bench --against {otherBuild} measures both builds in processes of their own, which "
                + "would write their pictures over each other, so '--pictures' cannot be asked for in this "
                + "mode. Nothing was measured.";
        }

        // The folder is not made here: a mistyped path would then leave a folder behind instead of saying so.
        return Directory.Exists(folder)
            ? null
            : $"econ bench --pictures '{folder}' writes into a folder that is already there, and that one is "
                + "not. Nothing was measured.";
    }

    // The pictures a scenario can draw of the pass it has just run, written under where --pictures said. Asked
    // for after the pass and before anything of the scenario's own report is read, so the paths the writing
    // left behind are in that report and nothing the writing costs is measured. A scenario's own code writes
    // them, and it may be a mod's, so what it throws is caught here as what its pass throws is (Measured).
    public static bool Written(BenchmarkScenario scenario, string? folder, TextWriter error)
    {
        if (folder is null || scenario.WritePictures is not { } writePictures)
        {
            return true;
        }

        var mine = FolderOfItsOwn(scenario.Name, folder);
        try
        {
            Directory.CreateDirectory(mine);
            writePictures(mine);
            return true;
        }
        catch (Exception threw)
        {
            error.WriteLine(
                $"Scenario '{scenario.Name}' threw {threw.GetType().Name} writing its pictures into "
                + $"'{mine}': '{threw.Message}'.");
            return false;
        }
    }

    // Each scenario writes under a folder of its own, named as its ID is: two scenes of one suite name their
    // pages alike (atlas-page-0.png), and in one folder the pass measured second would write over the first's
    // pictures, leaving the first scenario's report naming pictures of what the second cached. The pack and
    // the name are the two halves of the ID, so nested they cannot collide and neither can hold the ':' that
    // Windows refuses in a path.
    private static string FolderOfItsOwn(string scenarioName, string folder)
    {
        var halves = scenarioName.Split(':');
        return Path.Combine(folder, halves[0], halves[1]);
    }
}
