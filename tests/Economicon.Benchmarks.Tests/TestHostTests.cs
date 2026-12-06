// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime;
using NUnit.Framework;

namespace Economicon.Benchmarks.Tests;

public class TestHostTests
{
    // The allocation tests read GC.GetAllocatedBytesForCurrentThread before and after the measured calls. When
    // a background collection ends its mark phase the runtime drops every thread's allocation buffer without
    // taking the unused part off that count, so the reading rises by up to 8 KB that nobody allocated
    // (progress.md of m0-diagnostics, T16). The project file switches background collection off; the mode a
    // host starts in says whether it did.
    [Test]
    public void Collector_InThisTestHost_NeverCollectsInTheBackground()
    {
        Assert.That(GCSettings.LatencyMode, Is.EqualTo(GCLatencyMode.Batch));
    }
}
