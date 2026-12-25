// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// What a run says on its way out: that it stopped on an error nothing caught, and what became of the report
/// (<see cref="CrashGuard"/>). The error goes out before the report is attempted, so a report that cannot be
/// written takes nothing with it and a run says the same about the error either way (goal.md).
/// </summary>
/// <remarks>
/// Every line is written in pieces, from text that is already there, so that nothing here needs a new string:
/// a run that has no memory left is the one that most needs to be able to say so.
/// </remarks>
internal static class LastWords
{
    /// <summary>What a run says before it says what became of its report, whatever became of it.</summary>
    internal const string StoppedOnAnUnhandledError = "The engine stopped on an unhandled error.";

    internal const string TheReportIsIn = "Its report is in ";

    internal const string NoReportBecause = "No report was written: ";

    internal const string TheReportWasGivenUp =
        "No report was written: it took longer than a report may take.";

    /// <summary>
    /// Says what a run ends on, with nothing of its own to make: the message is the one the error already
    /// holds.
    /// </summary>
    internal static void SayTheRunStoppedOn(TextWriter say, Exception error)
    {
        say.WriteLine(StoppedOnAnUnhandledError);
        say.WriteLine(error.Message);
    }

    /// <summary>Says where the report of this crash was written.</summary>
    internal static void SayTheReportIsIn(TextWriter say, string? folder)
    {
        say.Write(TheReportIsIn);
        say.WriteLine(folder);
    }

    /// <summary>
    /// Says there is no report and why: a run that stopped because there was no memory left is the one that
    /// most needs to be able to say so (goal.md).
    /// </summary>
    internal static void SayThereIsNoReportBecause(TextWriter say, Exception stopped)
    {
        say.Write(NoReportBecause);
        say.WriteLine(stopped.Message);
    }
}
