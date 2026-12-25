// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// A mod a crash report names, as the report names it: the pack it came from, that pack's version and the
/// module the engine had loaded of it. Whoever reads a report reads the mod's own id, never a number of the
/// run's (.claude/rules/moddability.md).
/// </summary>
internal sealed record ReportMod(string? Id, string? Version, string? Module);
