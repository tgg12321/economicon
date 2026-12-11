// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Net.Tests;

public class NetStaticStateTests
{
    // Economicon.Net sets no tier, so the determinism analyzers do not hold it to the rule as it compiles
    // (quality/Economicon.props): this is the whole check. A loopback network holds every peer's inbox, and a
    // static one would let two networks in one process see each other's messages.
    [Test]
    public void EconomiconNet_HoldsNoStaticStateANetworkCouldReachOrChange()
    {
        var state = StaticState.FieldsThatCouldChange("Economicon.Net.dll");

        Assert.That(state, Is.Empty);
    }
}
