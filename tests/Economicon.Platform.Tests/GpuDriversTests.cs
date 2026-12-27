// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.Tests;

// SDL answers for its GPU drivers out of a table it compiled in, so this fixture starts nothing: no SDL, no
// App and no GPU device. That is what lets the list be the option list of a setting read at start-up.
public class GpuDriversTests
{
    [Test]
    public void GpuDrivers_WithNoAppStarted_AreTheBackendsSdlCompiledInForThisSystem()
    {
        TestContext.Out.WriteLine($"GPU drivers: {string.Join(", ", App.GpuDrivers)}");

        Assert.That(App.GpuDrivers, Is.EqualTo(SdlGpu.BackendsOfThisSystem));
    }

    [Test]
    public void GpuDrivers_ReadASecondTime_AreTheSameNamesInTheSameOrder()
    {
        var first = App.GpuDrivers;

        var second = App.GpuDrivers;

        Assert.That(second, Is.EqualTo(first));
    }
}
