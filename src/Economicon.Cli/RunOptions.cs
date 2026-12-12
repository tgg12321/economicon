// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What the verbs that run scenarios were told: the scenario file, where to write their run folders, how
/// many threads a world's systems may split their work across, whether to leave a trace, whether to capture
/// the ticks that go over the hitch budget, and whether to answer in JSON. <c>econ run</c> and
/// <c>econ sweep</c> take all of these the same way; a verb's own options are the verb's to take, as the
/// sweep's seed range is.
/// </summary>
internal sealed class RunOptions
{
    /// <summary>The scenario file, or empty where the command line named none.</summary>
    public string Scenario { get; private set; } = "";

    /// <summary>Where the run folder is made.</summary>
    public string RunsFolder { get; private set; } = Program.DefaultRunsFolder;

    /// <summary>
    /// The thread count the command line gave, or null where it gave none and the scenario's own setting or
    /// the host's default decides (<see cref="ScenarioSettings.WorkerThreads"/>, <see cref="JobThreads"/>).
    /// </summary>
    public int? JobThreads { get; private set; }

    /// <summary>Whether to write <c>trace.json</c> as well.</summary>
    public bool WritesTrace { get; private set; }

    /// <summary>
    /// Whether to capture the ticks that go over the hitch budget. On unless the command line says
    /// otherwise, as the world's store access check is: a run of these verbs is a development run, and a run
    /// whose numbers are being measured turns it off (goal.md, Debug runs).
    /// </summary>
    public bool CapturesHitches { get; private set; } = true;

    /// <summary>Whether to answer in JSON instead of as text.</summary>
    public bool AnswersInJson { get; private set; }

    /// <summary>
    /// Takes the option at the front of <paramref name="rest"/> and answers how many words of it that took,
    /// or 0 where the front of it is no option of these verbs and none was taken.
    /// </summary>
    public int Take(ReadOnlySpan<string> rest)
    {
        switch (rest)
        {
            case ["--json", ..]:
                AnswersInJson = true;
                return 1;
            case ["--trace", ..]:
                WritesTrace = true;
                return 1;
            case ["--hitches", ..]:
                CapturesHitches = true;
                return 1;
            case ["--no-hitches", ..]:
                CapturesHitches = false;
                return 1;
            case ["--runs", var folder, ..]:
                RunsFolder = folder;
                return 2;
            case ["--threads", var count, ..] when Program.IsAThreadCount(count, out var told):
                JobThreads = told;
                return 2;
            case [var named, ..] when !named.StartsWith('-') && Scenario.Length == 0:
                Scenario = named;
                return 1;
            default:
                return 0;
        }
    }
}
