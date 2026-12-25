// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Reflection;
using Economicon.Content;
using Economicon.Core;
using Economicon.Host;
using Economicon.Reports;
using Economicon.Sim;

namespace SampleScene.Run;

/// <summary>
/// What a game does about crashes, in the sample: it installs a guard before anything else, says what the
/// run before this one came to, and runs the whole of the frame thread through the guard, so that an error
/// nothing else caught leaves a report and ends the process with it. A run that names no reports folder does
/// none of this and behaves exactly as it did before.
/// </summary>
internal static class TheCrashGuardOfTheSample
{
    /// <summary>The version of this program, which stands for the version of the game in a report.</summary>
    public static string VersionOfThisProgram =>
        typeof(TheCrashGuardOfTheSample).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "unknown";

    /// <summary>What a start says about the run before it, where that run ended badly.</summary>
    public const string TheLastRunCrashed = "The last run crashed. Its report is in ";

    /// <summary>What a start says about the save such a run can be sent back to.</summary>
    public const string TheWayBackIs = "The way back from it is ";

    /// <summary>
    /// Installs the guard for a run whose line named a reports folder, says what the run before it came to
    /// on <paramref name="output"/>, and answers the guard; or none, where the line named no folder. The
    /// report names the tick <paramref name="ticks"/> has by then been told of, and holds the lines the run's
    /// log kept in <paramref name="recentLog"/>, where the run keeps any.
    /// </summary>
    public static CrashGuard? InstalledFor(
        SampleSceneArguments arguments,
        TextWriter output,
        TheTickTheRunReached ticks,
        RecentLines? recentLog)
    {
        if (arguments.Reports is not { } folder)
        {
            return null;
        }

        var guard = CrashGuard.Install(folder, TimeProvider.System, () => ticks.Now, recentLog);
        var last = HowTheLastRunEnded.TheRunBefore(guard.RunsThatDidNotEnd);
        if (last.Badly)
        {
            output.WriteLine(TheLastRunCrashed + last.Report);
            if (last.LastGoodSave is { } save)
            {
                output.WriteLine(TheWayBackIs + save);
            }
        }

        return guard;
    }

    /// <summary>
    /// Tells <paramref name="guard"/> what this run is, as a game does while it loads: the tick its host has
    /// reached, the version of the program the player is running, the packs it loaded in order with the
    /// fingerprint of what <paramref name="loaded"/> came out as, and the graphics device and driver, which
    /// only the host knows and only once it has made one. A report names whatever was published last; a run
    /// with no guard tells nothing and is told nothing.
    /// </summary>
    public static void WhatThisRunIs(
        CrashGuard? guard,
        TheTickTheRunReached? ticks,
        PackSet packs,
        GameHost host,
        ContentFingerprint loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        if (guard is null)
        {
            return;
        }

        ticks?.AskedOf(() => host.Tick);
        guard.Facts = new CrashFacts
        {
            Game = VersionOfThisProgram,
            Packs = ThePacksInOrder(packs),
            ContentFingerprint = loaded.ToString(),
        };
        guard.Machine = guard.Machine with
        {
            GraphicsDevice = host.GpuDevice,
            GraphicsDriver = host.GpuBackend,
        };
    }

    private static ImmutableArray<VersionedId> ThePacksInOrder(PackSet packs) =>
        [.. packs.Packs.Select(pack => new VersionedId(pack.Manifest.Id, pack.Manifest.Version.ToString()))];
}
