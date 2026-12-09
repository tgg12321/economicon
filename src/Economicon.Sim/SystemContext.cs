// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a system is told about the tick it is running in. Passed <c>in</c>, so running a system costs no
/// allocation; a system reaches everything else through what its module handed it when it was created.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct SystemContext
{
    internal SystemContext(long tick, WorldSeed seed, NamespacedId system)
    {
        Tick = tick;
        Seed = seed;
        System = system;
    }

    /// <summary>The number of the tick being run: 0 for a new world's first tick.</summary>
    public long Tick { get; }

    /// <summary>
    /// The world's random root. A draw a system takes is <c>RandomSource.ForEntity(ctx.Seed, ctx.System,
    /// entity, ctx.Tick)</c>, so the same world gives the same draws on every machine and no two systems of
    /// one tick share a stream.
    /// </summary>
    public WorldSeed Seed { get; }

    /// <summary>The ID of the system being run, so what it logs and draws is keyed by its own identity.</summary>
    public NamespacedId System { get; }
}
