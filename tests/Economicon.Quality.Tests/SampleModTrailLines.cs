// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The lines <c>.github/sample-mod-trail.ps1</c> writes into every machine's copy of the sample mod's trail,
/// named in one place: the script writes them, the comparing job is told to require them, and the tests of
/// the script and of the workflow hold them to the same names
/// (work/m6-sample-mod/goal.md, *Done when*, "the same state hash ... on all three systems in CI").
/// </summary>
internal static class SampleModTrailLines
{
    /// <summary>
    /// The content the run was made of: the packs with their versions and the hash over every resolved def.
    /// The whole fingerprint is not on it, because the number folds in the bytes of the assembly each
    /// machine built for itself, which no two builds share (work/m6-sample-mod/progress.md, T6).
    /// </summary>
    public const string Content = "samplemod:content";

    /// <summary>One per tick of the run: the state the world reached, which every machine must reach too.</summary>
    public const string Tick = "samplemod:tick";

    /// <summary>Both names as compare-trails.ps1 takes them: one comma-separated -Required string.</summary>
    public const string Required = Content + "," + Tick;
}
