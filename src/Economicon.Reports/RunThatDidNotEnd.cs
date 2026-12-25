// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// A run the next start found had not ended properly - killed, faulted where no code could catch it, or cut
/// off with the power - and the report it wrote from what that run had left on disk. A game reads these when
/// it starts, so that it can offer the player the way back (goal.md, "The way back").
/// </summary>
/// <param name="Report">The folder the report of that run was written in.</param>
/// <param name="LastGoodSave">
/// The last save that run wrote from a world that had not faulted, or none where it had saved nothing.
/// </param>
public sealed record RunThatDidNotEnd(string Report, string? LastGoodSave);
