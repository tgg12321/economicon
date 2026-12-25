// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Reports;

/// <summary>
/// The lines every mod of a run adds to its crash report. A mod says what it was doing in words of its own,
/// which a reader of the report gets beside the error (goal.md, "Moddability").
/// </summary>
/// <remarks>
/// Every line here is a mod's own code, written for a process that is still well and run in one that is not,
/// so all of them together get one thread and one share of the report's time limit: a mod that will never
/// return costs the lines of the mods after it and never the report, and what the mods before it wrote is in
/// the manifest all the same.
/// </remarks>
internal static class ModsOwnLines
{
    /// <summary>
    /// How many characters of one mod's own lines a report holds. Enough for a mod to say what it was doing
    /// and the few numbers that go with it, and small enough that a run with many mods still leaves a report
    /// the owner can read and send on.
    /// </summary>
    internal const int CharactersFromAMod = 4 * 1024;

    /// <summary>
    /// The lines each mod of <paramref name="mods"/> adds, gathered before the manifest is rendered and
    /// given up after <paramref name="limit"/>.
    /// </summary>
    internal static ImmutableArray<LinesAModWrote> Of(ImmutableArray<ModInTheRun> mods, TimeSpan limit)
    {
        // IsDefaultOrEmpty, not Length: a run that handed over an array it never made must not take the
        // report down with it (ReportJson). No thread at all where no mod has lines to add, which is every
        // run of the engine's own tools and every game whose mods leave the method alone.
        if (mods.IsDefaultOrEmpty || TheFirstWithLines(mods) is not { } first)
        {
            return [];
        }

        // A slot per mod, filled in by the thread below. Written and read as one reference each, because a
        // thread the report abandoned is still running and Join answered no, which is no barrier.
        var written = new LinesAModWrote?[mods.Length];
        try
        {
            var writing = new Thread(() => FillIn(written, mods))
            {
                Name = "Crash report mod lines",
                IsBackground = true,
            };
            writing.Start();
            return Gathered(written, mods, finished: writing.Join(limit));
        }
        catch (Exception failed)
        {
            // There was not enough left to start the thread at all: no memory for one. It is recorded
            // against the mod that would have been asked first, as a mod that held the thread up is, so that
            // a reader is told there are no lines and why; the mods' lines cost their own place in the
            // manifest and never the report.
            return [new LinesAModWrote(first, Lines: null, Cut: 0, failed.Message)];
        }
    }

    private static ModInTheRun? TheFirstWithLines(ImmutableArray<ModInTheRun> mods)
    {
        foreach (var mod in mods)
        {
            if (mod.ReportLines is not null)
            {
                return mod;
            }
        }

        return null;
    }

    private static void FillIn(LinesAModWrote?[] written, ImmutableArray<ModInTheRun> mods)
    {
        for (var mod = 0; mod < mods.Length; mod++)
        {
            if (mods[mod].ReportLines is not null)
            {
                Volatile.Write(ref written[mod], TheLinesOf(mods[mod]));
            }
        }
    }

    private static LinesAModWrote TheLinesOf(ModInTheRun mod)
    {
        var lines = new BoundedLines(CharactersFromAMod);
        try
        {
            mod.ReportLines!(lines);
        }
        catch (Exception failed)
        {
            // The top of a mod's own code: what a mod throws from its report lines is this mod's own fault
            // and is recorded against it, and every other mod and every other part of the report still goes
            // in (goal.md, "Moddability").
            return new LinesAModWrote(mod, lines.Kept(), lines.Cut, failed.Message);
        }

        return new LinesAModWrote(mod, lines.Kept(), lines.Cut, NotWritten: null);
    }

    // Only the mods that had something to say: one that wrote nothing, cut nothing and threw nothing is
    // already in the report's own list of what the run had loaded, and a line saying it was silent is noise.
    // Where the thread was abandoned, the first mod it had not finished is the one it was held up by; the
    // mods after that one were never asked, and the manifest names only what a reader can go by.
    private static ImmutableArray<LinesAModWrote> Gathered(
        LinesAModWrote?[] written, ImmutableArray<ModInTheRun> mods, bool finished)
    {
        var gathered = ImmutableArray.CreateBuilder<LinesAModWrote>(mods.Length);
        for (var mod = 0; mod < mods.Length; mod++)
        {
            if (Volatile.Read(ref written[mod]) is { } lines)
            {
                if (lines.Lines?.Length > 0 || lines.Cut > 0 || lines.NotWritten is not null)
                {
                    gathered.Add(lines);
                }
            }
            else if (!finished && mods[mod].ReportLines is not null)
            {
                gathered.Add(new LinesAModWrote(mods[mod], Lines: null, Cut: 0, CrashReport.TookTooLong));
                break;
            }
        }

        return gathered.DrainToImmutable();
    }
}
