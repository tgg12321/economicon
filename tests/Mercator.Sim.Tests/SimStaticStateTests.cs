// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Testing;
using NUnit.Framework;

namespace Mercator.Sim.Tests;

public class SimStaticStateTests
{
    // All state belongs to a World, and many worlds run in one process (the determinism rule): a static field
    // that can be assigned, or one holding something whose insides can change, would be shared by every world
    // in the process and would make one world's results depend on another's. Anything but a constant or a
    // readonly number, character, boolean or string fails, and whoever has a reason for one says so here.
    [Test]
    public void MercatorSim_HoldsNoStaticStateAWorldCouldReachOrChange()
    {
        var state = StaticState.FieldsThatCouldChange("Mercator.Sim.dll");

        Assert.That(state, Is.Empty);
    }
}
