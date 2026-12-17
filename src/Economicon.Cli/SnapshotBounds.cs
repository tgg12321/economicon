// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What every verb that reads a snapshot file bounds itself by: how much of a file it will read before
/// refusing it, and how much of an answer it prints before saying where the next page starts. One set of
/// bounds, so <c>econ inspect</c> and <c>econ diff</c> accept and refuse the same files.
/// </summary>
internal static class SnapshotBounds
{
    /// <summary>
    /// How much of a list or of an answer's page one page holds where the command line asks for no other
    /// size: the page size a scenario's listings use, so a snapshot's lists are bounded the same way a
    /// run's are.
    /// </summary>
    public const int DefaultLimit = ScenarioSettings.DefaultPageSize;

    /// <summary>
    /// The largest chunk a verb will read: the largest the snapshot form itself allows, so no file the
    /// writer can write is refused for its chunks. What bounds a file that claims more than this PC can
    /// hold is the limit on its uncompressed bytes.
    /// </summary>
    public const int LargestChunkBytes = 1 << 28;

    /// <summary>
    /// The most bytes of state a verb will read out of a snapshot where the command line asks for no other
    /// limit: the engine's largest scenario world saves 32 MB of state, so this leaves a game's room to be
    /// several times larger and still refuses a file claiming more than a PC would hold.
    /// </summary>
    public const int MostUncompressedBytes = 256 << 20;

    /// <summary>
    /// The largest page of an answer or a list a verb will print: a thousand rows is what a query of the
    /// engine's largest scenario world is measured at (work/m2-queries-watches, T4), and it keeps the
    /// output of one command something a person and an agent can read.
    /// </summary>
    public const int LargestLimit = 1_000;

    /// <summary>
    /// How an answer on a snapshot is bounded: the same default page as a run's listings, and no page over
    /// what one command prints.
    /// </summary>
    public static StateLimits TheLimits => StateLimits.Of(DefaultLimit, LargestLimit);
}
