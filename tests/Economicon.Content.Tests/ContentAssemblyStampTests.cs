// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

public class ContentAssemblyStampTests
{
    [Test]
    public void Stamp_OnEconomiconContent_IsTierL()
    {
        // Loaded by name: the project defines no type yet to reach it through.
        var content = Assembly.Load(new AssemblyName("Economicon.Content"));

        var stamp = content.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp?.Tier, Is.EqualTo(SimTier.L));
    }
}
