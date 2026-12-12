// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class SimStaticStateTests
{
    // All state belongs to a World, and many worlds run in one process (the determinism rule): a static field
    // that can be assigned, or one holding something whose insides can change, would be shared by every world
    // in the process and would make one world's results depend on another's. Anything but a constant or a
    // readonly number, character, boolean or string fails, and whoever has a reason for one says so here.
    [Test]
    public void EconomiconSim_HoldsNoStaticStateAWorldCouldReachOrChange()
    {
        var state = StaticState.FieldsThatCouldChange("Economicon.Sim.dll");

        Assert.That(state, Is.Empty);
    }
}
