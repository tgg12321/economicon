// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// Everything the guard holds about a run when it crashes, taken as one picture: what the run published
/// about itself, the machine it was on, the save it can be sent back to, and the command log it was
/// recording. One object rather than four reads, so that every part of a report describes the same moment.
/// </summary>
internal sealed record CrashedRun(CrashFacts Facts)
{
    /// <summary>The machine the run was on, as the guard read it while the process was still well.</summary>
    internal MachineFacts Machine { get; init; } = new();

    /// <summary>The last save written from a world that had not faulted, or none.</summary>
    internal string? LastGoodSave { get; init; }

    /// <summary>The command log the run was recording, or none where it was not recording.</summary>
    internal CommandLogBeingWritten? CommandLog { get; init; }
}
