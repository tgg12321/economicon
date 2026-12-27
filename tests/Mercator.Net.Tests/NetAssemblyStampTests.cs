// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Net.Tests;

public class NetAssemblyStampTests
{
    [Test]
    public void Stamp_OnMercatorNet_IsAbsent()
    {
        var net = typeof(ITransport).Assembly;

        var stamp = net.GetCustomAttribute<SimAssemblyAttribute>();

        Assert.That(stamp, Is.Null);
    }
}
