// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.CrashSmoke;

/// <summary>
/// How far a run's simulation has got, which the crash report names. It stands in for the real driver's tick:
/// this program has no world, and what the report has to show is that the number the guard was given at
/// start-up is read at the moment of the crash and not before it.
/// </summary>
internal sealed class SimulationTicks
{
    private long _reached;

    public long Reached => Volatile.Read(ref _reached);

    public void Advance() => Volatile.Write(ref _reached, Reached + 1);
}
