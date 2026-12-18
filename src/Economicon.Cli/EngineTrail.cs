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

    // 250,000 inputs a row folds in under 9 s for the whole trail on the owner's PC, inside the 60 s a CI
    // runner is given, and 128 sample lines a row leave the file at about 0.65 MB of the 1 MB bound with the
    // core-load section in it (progress.md, m1-acceptance T6 and T8).
    private const int InputsPerRow = 250_000;

    private const int SampleLines = 128;

    /// <summary>
    /// The trail's sections. The counts are the trail's own; a test takes a prefix of the input set and of
    /// the world's ticks, which is the same inputs and the same world for a fraction of the time.
    /// </summary>
    public static HashTrailSection[] Sections(
        int inputsPerRow = InputsPerRow, int sampleLines = SampleLines, int coreLoadTicks = CoreLoadTrail.Ticks) =>
    [
        // First: the one rounding per operation that every section below is computed with. A machine
        // that disagreed here would disagree about everything after it, so it is named here rather
        // than in a number whose formula it broke. Four lines, so the offsets it costs are few.
        new(UnfusedArithmetic.SectionName, UnfusedArithmetic.WriteTo),

        SectionOf("fixed64", NumberRows.Fixed64Operations(), inputsPerRow, sampleLines),
        SectionOf("dmath", NumberRows.DMathFunctions(), inputsPerRow, sampleLines),
        SectionOf("rng-draws", RandomRows.Draws(), inputsPerRow, sampleLines),

        // The float math library, after the numbers it is built beside and before the sections that write
        // their own lines: a tier A machine agrees here or it agrees about no world it generated
        // (work/m2-decimal-math/progress.md, T3).
        SectionOf("float-math", FloatMathRows.Functions(), inputsPerRow, sampleLines),

        // Beside it, the members of double and float the ban list keeps: what tier A may still call itself,
        // which has to hold on every machine as firmly as what the library answers (progress.md, T8).
        SectionOf("kept-math", KeptMathRows.Operations(), inputsPerRow, sampleLines),

        // The two sections whose results are not one operation over the input set: a fixed list of IDs, and
        // one script the allocator is walked through. Each writes its own lines rather than a row's.
        new($"{Name}:id-keys", IdKeys.WriteTo),
        new($"{Name}:entity-ids", trail => AllocatorScript.WriteTo(trail, inputsPerRow, sampleLines)),

        // Last, and the whole simulation tier at once: one core-load world's every store hashed at the end of
        // every tick (goal.md, *Done when*, "Machines"). Last of the sections built from the engine's own
        // numbers, so that the sections above write the same bytes at the same offsets as before it existed,
        // and a comparison that stops in it has already agreed on the numbers, the draws and the IDs its
        // results are built from.
        CoreLoadTrail.Section(coreLoadTicks),

        // After it, and the only section built from content: the sample world played once from the base pack
        // alone and once with every other sample pack over it, which is how the rules a pack of files alone
        // brings reach the comparison between machines (goal.md, *Done when*, "The same trail on every
        // operating system"). After core-load for the reason core-load is after the numbers: a comparison
        // that gets this far has already agreed on the arithmetic and on the tick loop these rules run in.
        PackRulesTrail.Section(),
    ];

    /// <summary>
    /// One section of the engine's trail: the rows it writes, in the one order every machine writes them in.
    /// </summary>
    public static HashTrailSection SectionOf(
        string name, TrailRow[] rows, int inputsPerRow = InputsPerRow, int sampleLines = SampleLines) =>
        new($"{Name}:{name}", trail => WriteRows(trail, rows, inputsPerRow, sampleLines));

    private static void WriteRows(HashTrail trail, TrailRow[] rows, int inputsPerRow, int sampleLines)
    {
        foreach (var row in rows)
        {
            row.WriteTo(trail, inputsPerRow, sampleLines);
        }
    }
}
