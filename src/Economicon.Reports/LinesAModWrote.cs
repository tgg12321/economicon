// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// What one mod's own report lines came to: the mod they are from, what it wrote within the bounds a report
/// holds it to, how much of what it wrote was cut, and why there are no more - a throw from the mod's own
/// code, or a report that had no more time for it.
/// </summary>
internal sealed record LinesAModWrote(ModInTheRun Mod, string? Lines, int Cut, string? NotWritten);
