// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleScene.Run;

/// <summary>
/// The tick the run has reached, which its crash report names. The guard is installed before the host that
/// knows the tick exists - a failure while the packs load has to leave a report too - so the guard asks
/// through this, and the run fills it in once its host is up. A run with no host yet is at tick zero.
/// </summary>
internal sealed class TheTickTheRunReached
{
    private Func<long>? _ask;

    /// <summary>The tick now, read from whatever a crash report is written on.</summary>
    public long Now => Volatile.Read(ref _ask) is { } ask ? ask() : 0;

    /// <summary>Tells it where the tick comes from, which a run does when it has a host to ask.</summary>
    public void AskedOf(Func<long> ask) => Volatile.Write(ref _ask, ask);
}
