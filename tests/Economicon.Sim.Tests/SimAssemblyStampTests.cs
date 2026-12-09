// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class SimAssemblyStampTests
{
    [Test]
    public void Stamp_OnEconomiconSim_IsTierL()
    {
        // Loaded by name: the project defines no type yet to reach it through.
        var simulation = Assembly.Load(new AssemblyName("Economicon.Sim"));

        var stamp = simulation.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp?.Tier, Is.EqualTo(SimTier.L));
    }
}
