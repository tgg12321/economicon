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
        var net = typeof(ITransport).Assembly;

        var stamp = net.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp, Is.Null);
    }
}
