// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using NUnit.Framework;

namespace Economicon.Core.Tests;

public class SimAssemblyAttributeTests
{
    [Test]
    public void Stamp_OnEconomiconCore_IsTierL()
    {
        var stamp = typeof(EngineInfo).Assembly.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp?.Tier, Is.EqualTo(SimTier.L));
    }

    [Test]
    public void Stamp_OnAssemblyBuiltWithoutATier_IsAbsent()
    {
        // This test project sets no <EconomiconSimTier> and builds under the same quality/Economicon.props.
        var stamp = typeof(SimAssemblyAttributeTests).Assembly.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp, Is.Null);
    }
}
