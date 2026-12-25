// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Reports;

namespace Economicon.Cli;

/// <summary>
/// What econ does about crashes, in the verbs that run a world: a verb whose line named a reports folder
/// installs the same guard a game's host installs, before it builds anything, so an error nothing in the
/// verb answers leaves a report there and ends the process with an engine error instead of reaching the
/// runtime. That folder is the one <c>econ report</c> is pointed at to read them back. A verb given no
/// folder installs no guard and ends exactly as it did before, as a sample run with no folder does; a verb
/// that only reads or prints takes no such folder at all.
/// </summary>
internal static class TheCrashGuardOfTheRun
{
    /// <summary>
    /// Installs the guard for a verb whose line named <paramref name="reportsFolder"/> and answers it, or
    /// none where the line named no folder. The report names the tick <paramref name="ticks"/> has by then
    /// been told of, so a crash before there is a world to ask still leaves one.
    /// </summary>
    /// <exception cref="IOException">The reports folder cannot be made or read.</exception>
    public static CrashGuard? InstalledFor(
        string? reportsFolder, TimeProvider time, TheTickTheRunReached ticks) =>
        reportsFolder is { } folder ? CrashGuard.Install(folder, time, () => ticks.Now) : null;

    /// <summary>
    /// Tells <paramref name="guard"/> what this run is, as a game's host does once it has loaded: the tick
    /// the run has reached and the packs it loaded in order, with the fingerprint of what they came out as.
    /// The version of a game is left as none, because econ is the engine running on its own
    /// (<see cref="CrashFacts.Game"/>). A report names whatever was published last.
    /// </summary>
    public static void WhatThisRunIs(CrashGuard? guard, TheTickTheRunReached ticks, ScenarioRun run)
    {
        ticks.AskedOf(() => run.TicksRun);
        if (guard is null)
        {
            return;
        }

        guard.Facts = new CrashFacts
        {
            Packs = ThePacksInOrder(run.Packs),
            ContentFingerprint = run.Fingerprint.ToString(),
        };
    }

    /// <summary>
    /// Tells <paramref name="guard"/> what a served run is: what any run is, and the token this serve's
    /// clients carry, which is the whole of a caller's authority over the world and which no report of this
    /// run may hold (goal.md, "Private by default").
    /// </summary>
    public static void WhatThisServeIs(
        CrashGuard? guard, TheTickTheRunReached ticks, ScenarioRun run, string token)
    {
        WhatThisRunIs(guard, ticks, run);
        guard?.KeepOutOfReports(token);
    }

    private static ImmutableArray<Reports.VersionedId> ThePacksInOrder(ImmutableArray<OrderedPack> packs) =>
        [.. packs.Select(static pack =>
            new Reports.VersionedId(pack.Manifest.Id, pack.Manifest.Version.ToString()))];
}
