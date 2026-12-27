// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using NUnit.Framework;

namespace Mercator.Core.Tests;

public class SimAssemblyAttributeTests
{
    [Test]
    public void Stamp_OnMercatorCore_IsTierL()
    {
        var stamp = typeof(EngineInfo).Assembly.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp?.Tier, Is.EqualTo(SimTier.L));
    }

    [Test]
    public void Stamp_OnAssemblyBuiltWithoutATier_IsAbsent()
    {
        // This test project sets no <MercatorSimTier> and builds under the same quality/Mercator.props.
        var stamp = typeof(SimAssemblyAttributeTests).Assembly.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp, Is.Null);
    }
}
