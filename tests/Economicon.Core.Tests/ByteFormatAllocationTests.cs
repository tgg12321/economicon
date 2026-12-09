// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class ByteFormatAllocationTests
{
    private const int LargeLimit = 64 * 1024 * 1024;

    // What a writer may cost before its first byte: the object and a first buffer, far under the limit.
    private const int SmallWriterBytes = 4 * 1024;

    // The limit is the most a caller will accept, not what it expects: a writer that took its limit's worth
    // of memory up front would make every generous limit a 64 MB allocation.
    [Test]
    public void Write_UnderALargeLimit_AllocatesForWhatIsWrittenAndNotForTheLimit()
    {
        var allocated = Allocation.Measure(
            warmUpRuns: 1,
            measuredRuns: 1,
            static _ => new ByteWriter(LargeLimit).WriteInt64(1));

        Assert.That(allocated, Is.LessThan(SmallWriterBytes));
    }
}
