// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a pass of <c>save-load</c> or <c>save-remap</c> reports as wrong, judged from the counts the pass
/// took: a load that did not come out right, and a remap that cost more than a load is allowed. Static, so a
/// test states the counts and reads the line without running a pass.
/// </summary>
internal sealed partial class SavedWorldLoad
{
    /// <summary>
    /// The faults of a pass whose loads did not all restore the state hash the save was written at. A load
    /// that leaves the world somewhere else has not loaded the save however fast it was, so this fails the
    /// scenario as a broken budget does (goal.md, <c>How it is measured</c>).
    /// </summary>
    public static IReadOnlyList<string> StateHashFaults(
        long loadsMeasured, long loadsMatched, ulong saved, ulong loaded)
    {
        if (loadsMeasured == 0)
        {
            return ["no measured tick of the pass loaded the save, so nothing was timed."];
        }

        if (loadsMatched == loadsMeasured)
        {
            return [];
        }

        return
        [
            FormattableString.Invariant(
                $"{loadsMeasured - loadsMatched} of {loadsMeasured} loads left the world at state hash 0x{loaded:X16} where the save was written at 0x{saved:X16}."),
        ];
    }

    /// <summary>
    /// The faults of a remap pass whose loads did not all come back with every content reference on this
    /// run's numbering. A load that left one reference pointing where the saving run numbered it has not
    /// remapped the save however fast it was, so this fails the scenario as a broken budget does: a remap
    /// that skips references is exactly how this measurement could flatter itself.
    /// </summary>
    public static IReadOnlyList<string> RemapFaults(
        long loadsMeasured, long loadsMatched, long referencesNotOnThisRun)
    {
        if (loadsMeasured == 0)
        {
            return ["no measured tick of the pass loaded the save, so nothing was timed."];
        }

        if (loadsMatched == loadsMeasured)
        {
            return [];
        }

        return
        [
            FormattableString.Invariant(
                $"{loadsMeasured - loadsMatched} of {loadsMeasured} loads came back holding {referencesNotOnThisRun} references the saving run's numbering and not this run's."),
        ];
    }

    /// <summary>
    /// The faults of a remap pass whose remap stage cost more than the goal allows a load
    /// (<paramref name="limitNanoseconds"/> per load). The stage is the whole of what the pack change costs,
    /// so a budget on it is the budget on the change, and it is judged per measured load rather than over the
    /// pass so one slow remap cannot hide behind the others.
    /// </summary>
    public static IReadOnlyList<string> RemapCostFaults(
        long loadsMeasured, long remapNanoseconds, long limitNanoseconds)
    {
        if (loadsMeasured == 0)
        {
            return [];
        }

        var each = remapNanoseconds / loadsMeasured;
        if (each <= limitNanoseconds)
        {
            return [];
        }

        return
        [
            FormattableString.Invariant(
                $"the remap stage cost {each} ns of each of {loadsMeasured} loads, over the {limitNanoseconds} ns a load it is allowed."),
        ];
    }
}
