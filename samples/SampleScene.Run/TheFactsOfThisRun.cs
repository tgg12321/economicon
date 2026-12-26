// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Reflection;
using Economicon.Content;
using Economicon.Host;
using Economicon.Reports;
using Economicon.Sim;

namespace SampleScene.Run;

/// <summary>
/// What any report of this run says about the run itself: the version of the program, the packs it loaded in
/// order with the fingerprint of what they came out as, and the machine it was drawing on. A crash report
/// and a moment report carry the same facts, so one place reads them and both use it.
/// </summary>
internal static class TheFactsOfThisRun
{
    /// <summary>The version of this program, which stands for the version of the game in a report.</summary>
    public static string VersionOfThisProgram =>
        typeof(TheFactsOfThisRun).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "unknown";

    /// <summary>
    /// The run as a report names it: this program's version, the packs <paramref name="packs"/> holds in the
    /// order they were loaded, and what the load of them came out as in <paramref name="loaded"/>.
    /// </summary>
    public static RunFacts Of(PackSet packs, ContentFingerprint loaded)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(loaded);
        return new RunFacts
        {
            Game = VersionOfThisProgram,
            Packs = ThePacksInOrder(packs),
            ContentFingerprint = loaded.ToString(),
        };
    }

    /// <summary>
    /// The machine this run is on, with the graphics device and driver <paramref name="host"/> made. Only
    /// the host knows those and only once the device exists, so this is read after it has one.
    /// </summary>
    public static MachineFacts TheMachineItDrawsWith(GameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return MachineFacts.OfThisMachine() with
        {
            GraphicsDevice = host.GpuDevice,
            GraphicsDriver = host.GpuBackend,
        };
    }

    private static ImmutableArray<VersionedId> ThePacksInOrder(PackSet packs) =>
        [.. packs.Packs.Select(pack => new VersionedId(pack.Manifest.Id, pack.Manifest.Version.ToString()))];
}
