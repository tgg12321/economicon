// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ sweep --json</c> prints: a short summary of the sweep and not its report. Whether every
/// world held, where the sweep's folder is, which seeds it swept, what the worlds came to in all, and a
/// page of them with the total beside it, so a sweep of a thousand worlds cannot fill a shell
/// (.claude/rules/visibility.md). Every world in full, with its ticks and its claims, is in the
/// <c>report.json</c> this names and in each world's own.
/// </summary>
internal sealed record SweepSummary(
    string Scenario,
    bool Pass,
    string RunId,
    string Folder,
    string Report,
    SeedRange Seeds,
    SweepTotals Totals,
    SweptWorlds Worlds)
{
    /// <summary>The sweep as it stands once every world has run, with its page of worlds as it was asked for.</summary>
    public static SweepSummary Of(
        SweepRun sweep, ScenarioFile scenario, SeedRange seeds, SweepTotals totals, int skipped,
        IReadOnlyList<SweptWorld> page)
    {
        ArgumentNullException.ThrowIfNull(sweep);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(totals);
        ArgumentNullException.ThrowIfNull(page);

        return new SweepSummary(
            scenario.Name.ToString(),
            totals.Pass,
            sweep.Folder.RunId,
            sweep.Folder.Path,
            RunFiles.Report,
            seeds,
            totals,
            new SweptWorlds(totals.Worlds, skipped, scenario.Settings.PageSize, page));
    }
}
