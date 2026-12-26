// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// Everything a moment report's manifest is written from, handed over once the evidence beside it is closed:
/// what the player wrote, what the run had loaded, and what became of each piece collected for the moment.
/// One object rather than four handovers, so that every line of a manifest describes the same request.
/// </summary>
public sealed record MomentEvidence
{
    /// <summary>
    /// The note the player submitted, kept exactly as it was typed, at most
    /// <see cref="MomentReport.MostNoteCharacters"/> UTF-16 units. An empty note is a report of a moment the
    /// player had nothing to say about, which is still a moment worth the evidence.
    /// </summary>
    public required string Note { get; init; }

    /// <summary>Which game was running and what it had loaded, so the report can be matched to a save.</summary>
    public required RunFacts Run { get; init; }

    /// <summary>The machine the run was on, as a report of a crash on it would name the machine.</summary>
    public MachineFacts Machine { get; init; } = new();

    /// <summary>
    /// What became of the picture, or none at all where the request asked for no picture.
    /// </summary>
    public PictureOfTheMoment? Picture { get; init; }

    /// <summary>What became of the save, or none at all where the request asked for no save.</summary>
    public SaveOfTheMoment? Save { get; init; }

    /// <summary>
    /// What became of the run's recent log, or none at all where the run kept no ring of recent lines.
    /// </summary>
    public RecentLogCopy? RecentLog { get; init; }
}
