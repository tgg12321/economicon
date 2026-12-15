// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One module of the run a replay records, as <c>econ replay --json</c> says it: the ID a replay, a save or
/// a scenario names it by, and the version of it the recording ran. Both are text, because a dense module
/// order means nothing outside the run that assigned it (.claude/rules/moddability.md).
/// </summary>
internal sealed record ReplayedModule(string Id, string Version);
