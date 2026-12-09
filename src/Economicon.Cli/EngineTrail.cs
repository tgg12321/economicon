// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The engine's hash trail, the one <c>econ hash-trail engine</c> writes: its sections, declared here as
/// <c>EngineSuite</c> declares the benchmark suite's. The trail's name is the one input that chooses what is
/// produced, so a later goal adds a section here and changes nothing in CI (progress.md, T1).
/// </summary>
public static class EngineTrail
{
    /// <summary>The trail's name, the word the verb is given and the pack its sections are named in.</summary>
    public const string Name = "engine";

    // 250,000 inputs a row folds in about 2.3 s for the whole trail on the owner's PC, 25 times inside the
    // 60 s a CI runner is given, and 128 sample lines a row leave the file at about 0.4 MB of the 1 MB bound
    // - room for the section a later goal adds (progress.md, T1).
    private const int InputsPerRow = 250_000;

    private const int SampleLines = 128;

    /// <summary>
    /// The trail's sections. The counts are the trail's own; a test takes a prefix of the input set, which is
    /// the same inputs and a fraction of the time.
    /// </summary>
    public static HashTrailSection[] Sections(int inputsPerRow = InputsPerRow, int sampleLines = SampleLines) =>
    [
        new($"{Name}:fixed64", trail => WriteRows(trail, NumberRows.Fixed64Operations(), inputsPerRow, sampleLines)),
    ];

    private static void WriteRows(HashTrail trail, TrailRow[] rows, int inputsPerRow, int sampleLines)
    {
        foreach (var row in rows)
        {
            row.WriteTo(trail, inputsPerRow, sampleLines);
        }
    }
}
