// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Reports;

namespace Economicon.CrashSmoke;

/// <summary>
/// What a run of this program says on start about the runs before it: the report of each that did not end
/// properly, the save it can be sent back to, every marker left where it was, and what was done with the
/// reports already in the folder. A game says this to the player; here it goes to standard output, so that a
/// test - and the owner - can see what a start made of what it found.
/// </summary>
public static class WhatAStartSays
{
    /// <summary>What a start says about each run before it that did not end properly.</summary>
    public const string ARunDidNotEnd = "A run did not end properly. Its report is in ";

    /// <summary>What a start says about the save such a run can be sent back to.</summary>
    public const string TheWayBackIs = "The way back from it is ";

    /// <summary>What a start says about each marker it found and left where it was.</summary>
    public const string AMarkerLeftAlone = "A marker was left alone: ";

    /// <summary>What a start says about the reports that were in the folder before it.</summary>
    public const string TheReportsInTheFolderAre = "Reports in the folder: ";

    internal static async Task AboutTheRunsBeforeThisOneAsync(CrashGuard guard)
    {
        foreach (var run in guard.RunsThatDidNotEnd)
        {
            await Console.Out.WriteLineAsync(ARunDidNotEnd + run.Report).ConfigureAwait(false);
            if (run.LastGoodSave is { } save)
            {
                await Console.Out.WriteLineAsync(TheWayBackIs + save).ConfigureAwait(false);
            }
        }

        foreach (var ignored in guard.MarkersIgnored)
        {
            await Console.Out.WriteLineAsync(AMarkerLeftAlone + ignored).ConfigureAwait(false);
        }

        // The tidying this start did on its way past, so that it can be seen from outside the process until
        // econ reads the reports folder itself. Said only where there was something to do: a start that
        // found a folder with nothing in it but its own reports says nothing at all.
        var (kept, removed, notTheEngines) = guard.Reports;
        if (removed > 0 || notTheEngines > 0)
        {
            var tidying = FormattableString.Invariant(
                $"{kept} kept, {removed} removed, {notTheEngines} not the engine's");
            await Console.Out.WriteLineAsync(TheReportsInTheFolderAre + tidying).ConfigureAwait(false);
        }
    }
}
