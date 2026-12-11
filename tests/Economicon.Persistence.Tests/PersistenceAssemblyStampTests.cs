// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

public class PersistenceAssemblyStampTests
{
    [Test]
    public void Stamp_OnEconomiconPersistence_IsTierL()
    {
        // Loaded by name: the project defines no type yet to reach it through.
        var persistence = Assembly.Load(new AssemblyName("Economicon.Persistence"));

        var stamp = persistence.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp?.Tier, Is.EqualTo(SimTier.L));
    }
}
