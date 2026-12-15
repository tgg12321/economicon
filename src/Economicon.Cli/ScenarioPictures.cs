// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The pictures <c>econ bench --pictures &lt;folder&gt;</c> asks each scenario of a suite for,
/// written once a scenario's pass has run
/// (<see cref="BenchmarkScenario.WritePictures"/>). A scene that drew writes the pages of its glyph atlas
/// there, so whoever reads the report can open them and see what it cached (goal.md, <c>Visibility</c>).
/// </summary>
internal static class ScenarioPictures
{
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
