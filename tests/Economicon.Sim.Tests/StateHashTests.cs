// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The engine's state hash: xxHash3's 64 bits with seed 0 over the bytes it is handed, the same number on
/// every machine.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class StateHashTests
{
    // A store's bytes at any real size: past the 240 bytes where xxHash3 leaves its short-input paths for the
    // striped loop a table's columns go through.
    private const int LongInputBytes = 4_096;

    // The hash of LongInputBytes bytes that count up from 0 and wrap at 256, computed by the package itself
    // in a scratch program (work/m1-table-stores-hashing/progress.md, T1): CI holds the three machines to it.
    private const ulong HashOfTheLongInput = 0xEB4B7C3707879151;

    // Enough runs that a byte allocated once a call shows.
    private const int WarmUpRuns = 2;
    private const int MeasuredRuns = 100;

    // xxHash3's own published values for seed 0, from the test table of the package's source
    // (dotnet/runtime, src/libraries/System.IO.Hashing/tests/XxHash3Tests.cs): the empty input and inputs on
    // three of the algorithm's short-input paths. A hash with another seed, another width or another
    // algorithm reaches none of them.
    [TestCase("", 0x2D06800538D394C2UL)]
    [TestCase("Z", 0x2753D05A8F320003UL)]
    [TestCase("fCiJ", 0x4D5538D13E22C840UL)]
    [TestCase("uOnyD2tQQ7v", 0xAF35B06DF6C0DEB4UL)]
    public void Of_APublishedInput_IsXxHash3In64BitsWithSeedZero(string ascii, ulong published)
    {
        var hash = StateHash.Of(Encoding.ASCII.GetBytes(ascii));

        Assert.That(hash, Is.EqualTo(published));
    }

    [Test]
    public void Of_AnInputPastTheShortPaths_IsTheSameNumberOnEveryMachine()
    {
        var hash = StateHash.Of(BytesCountingUp());

        Assert.That(hash, Is.EqualTo(HashOfTheLongInput));
    }

    [Test]
    public void Of_OneByteChanged_IsAnotherHash()
    {
        var bytes = BytesCountingUp();
        var before = StateHash.Of(bytes);

        bytes[LongInputBytes / 2] ^= 1;

        Assert.That(StateHash.Of(bytes), Is.Not.EqualTo(before));
    }

    [Test]
    public void Of_AfterWarmUp_AllocatesNothing()
    {
        var bytes = BytesCountingUp();
        ulong latest = 0;

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => latest = StateHash.Of(bytes));

        Assert.That(allocated, Is.Zero);

        // The hash left the measured call: proof the calls really ran and were not elided.
        Assert.That(latest, Is.EqualTo(HashOfTheLongInput));
    }

    private static byte[] BytesCountingUp()
    {
        var bytes = new byte[LongInputBytes];
        for (var index = 0; index < bytes.Length; index++)
        {
            bytes[index] = (byte)index;
        }

        return bytes;
    }
}
