// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Session.Tests;

public class SessionAssemblyStampTests
{
    [Test]
    public void Stamp_OnEconomiconSession_IsTierL()
    {
        // Loaded by name: the project defines no type yet to reach it through.
        var session = Assembly.Load(new AssemblyName("Economicon.Session"));

        var stamp = session.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp?.Tier, Is.EqualTo(SimTier.L));
    }
}
