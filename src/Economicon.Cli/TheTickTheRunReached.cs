// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The tick a verb's world has reached, which its crash report names. The guard is installed before the
/// world that knows the tick exists - a failure while the packs load has to leave a report too - so the
/// guard asks through this, and the verb fills it in once it has a world to ask. Nothing built yet is tick
/// zero.
/// </summary>
internal sealed class TheTickTheRunReached
{
    private Func<long>? _ask;

    /// <summary>The tick now, read from whatever thread a crash report is written on.</summary>
    public long Now => Volatile.Read(ref _ask) is { } ask ? ask() : 0;

    /// <summary>Tells it where the tick comes from, which a verb does when it has a world to ask.</summary>
    public void AskedOf(Func<long> ask) => Volatile.Write(ref _ask, ask);
}
