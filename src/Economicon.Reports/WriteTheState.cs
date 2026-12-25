// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// Writes a world copied at a tick boundary into a moment report's save. Run on the thread the host keeps
/// for a report, never on the simulation's: the compressing and the file are the whole cost of a save, and
/// no tick waits for either.
/// </summary>
/// <param name="to">The report's own save file, which the report opens and closes.</param>
public delegate void WriteTheState(Stream to);
