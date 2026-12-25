// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// The command log a recording run is writing: where it is, and how to get the commands still in the
/// writer's buffer into it. A report copies it, so that a crash of a recorded run can be played again.
/// </summary>
/// <param name="Path">The file the run records its commands to.</param>
/// <param name="Flush">
/// Puts the commands buffered so far in the file. The command that brought the run down is among them, and
/// without it a replay stops before the error it is meant to reach.
/// </param>
public sealed record CommandLogBeingWritten(string Path, Action Flush);
