// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Testing;
using NUnit.Framework;

namespace Mercator.Net.Tests;

public class NetStaticStateTests
{
    // Mercator.Net sets no tier, so the determinism analyzers do not hold it to the rule as it compiles
    // (quality/Mercator.props): this is the whole check. A loopback network holds every peer's inbox, and a
    // static one would let two networks in one process see each other's messages.
    [Test]
    public void MercatorNet_HoldsNoStaticStateANetworkCouldReachOrChange()
    {
        var state = StaticState.FieldsThatCouldChange("Mercator.Net.dll");

        Assert.That(state, Is.Empty);
    }
}
