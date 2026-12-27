// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Persistence.Tests;

public class PersistenceAssemblyStampTests
{
    [Test]
    public void Stamp_OnMercatorPersistence_IsTierL()
    {
        // Loaded by name: the project defines no type yet to reach it through.
        var persistence = Assembly.Load(new AssemblyName("Mercator.Persistence"));

        var stamp = persistence.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp?.Tier, Is.EqualTo(SimTier.L));
    }
}
