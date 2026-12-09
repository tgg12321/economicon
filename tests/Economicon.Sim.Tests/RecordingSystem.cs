// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that writes the ID and tick it was handed into a shared list. The schedule's order is read off
/// <see cref="World"/> itself, so this is only for showing that a tick really runs the systems, and runs them
/// on the thread that called <see cref="World.Advance"/>.
/// </summary>
internal sealed class RecordingSystem(List<NamespacedId> ran) : ISystem
{
    /// <summary>The entity every run draws for.</summary>
    internal const long DrawnEntity = 7;

    /// <summary>How many ticks have run this system.</summary>
    internal int Runs { get; private set; }

    /// <summary>The thread the last tick ran this system on.</summary>
    internal int Thread { get; private set; }

    /// <summary>The tick number the last run was handed.</summary>
    internal long LastTick { get; private set; }

    /// <summary>The world seed the last run was handed.</summary>
    internal WorldSeed LastSeed { get; private set; }

    /// <summary>
    /// The draw the last run took for <see cref="DrawnEntity"/>, keyed only by what its context told it.
    /// </summary>
    internal ulong LastDraw { get; private set; }

    public void Run(in SystemContext context)
    {
        Runs++;
        Thread = Environment.CurrentManagedThreadId;
        LastTick = context.Tick;
        LastSeed = context.Seed;
        LastDraw = RandomSource.ForEntity(context.Seed, context.System, DrawnEntity, context.Tick).NextBits();
        ran.Add(context.System);
    }
}
