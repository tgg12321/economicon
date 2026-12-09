// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// An invariant that keeps nothing but the ticks it was checked on, so a test can read which ticks of a run
/// reached it rather than counting checks and trusting the arithmetic.
/// </summary>
internal sealed class RecordingInvariant : IInvariant
{
    private readonly List<long> _checkedOn = [];

    /// <summary>The ticks this invariant was checked on, in the order the checks came.</summary>
    internal IReadOnlyList<long> CheckedOn => _checkedOn;

    public void Check(in InvariantContext context) => _checkedOn.Add(context.Tick);
}
