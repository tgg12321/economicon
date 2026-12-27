// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ scenes</c> prints: one result per scene, in the order the scenes were measured, and how many
/// of them held every limit, missed one, or could not be measured at all. A run that misses a limit in one
/// scene still measures the scenes after it, so a reader counts the three rather than reading one verdict.
/// </summary>
internal sealed record ScenesReport(
    IReadOnlyList<SceneResult> Scenes, int Passed, int Missed, int CouldNotBeMeasured)
{
    /// <summary>The report of a run that left <paramref name="scenes"/>, counted by what each of them says.</summary>
    public static ScenesReport Of(IReadOnlyList<SceneResult> scenes)
    {
        ArgumentNullException.ThrowIfNull(scenes);

        var passed = 0;
        var missed = 0;
        var couldNotBeMeasured = 0;
        foreach (var scene in scenes)
        {
            if (scene.CouldNotBeMeasured is not null)
            {
                couldNotBeMeasured++;
            }
            else if (scene.Passed)
            {
                passed++;
            }
            else
            {
                missed++;
            }
        }

        return new ScenesReport(scenes, passed, missed, couldNotBeMeasured);
    }

    /// <summary>
    /// What the run leaves for the shell: a scene that could not be measured is an engine error, because
    /// nothing was measured for it and the run cannot say whether its limits hold; a scene that missed a
    /// limit is the work's own failure, as it is for <c>econ bench</c> itself (design section 9).
    /// </summary>
    public int TheExitCode => CouldNotBeMeasured > 0
        ? ExitCode.EngineError
        : Missed > 0 ? ExitCode.ScenarioFailed : ExitCode.Ok;
}
