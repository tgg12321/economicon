// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Sim.Tests;

public class SimAssemblyStampTests
{
    [Test]
    public void Stamp_OnMercatorSim_IsTierL()
    {
        // Loaded by name: the project defines no type yet to reach it through.
        var simulation = Assembly.Load(new AssemblyName("Mercator.Sim"));

        var stamp = simulation.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp?.Tier, Is.EqualTo(SimTier.L));
    }
}
