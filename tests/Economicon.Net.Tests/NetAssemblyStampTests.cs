// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Net.Tests;

public class NetAssemblyStampTests
{
    [Test]
    public void Stamp_OnEconomiconNet_IsAbsent()
    {
        // Loaded by name: the project defines no type yet to reach it through.
        var net = Assembly.Load(new AssemblyName("Economicon.Net"));

        var stamp = net.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp, Is.Null);
    }
}
