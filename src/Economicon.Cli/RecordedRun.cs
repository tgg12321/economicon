// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a recording run of <c>econ bench --record</c> stored for one scenario: which of the runs that make a
/// baseline this was, how many make one, and the baseline it wrote, which is none until this run was the last
/// of them (work/m1-measurement/progress.md, T17).
/// </summary>
internal sealed record RecordedRun(int Run, int OfRuns, ScenarioBaseline? Baseline);
