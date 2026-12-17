// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>An invariant that checks nothing, for the tests that only care where it comes in check order.</summary>
internal sealed class NothingInvariant : IInvariant
{
    public void Check(in InvariantContext context)
    {
    }
}
