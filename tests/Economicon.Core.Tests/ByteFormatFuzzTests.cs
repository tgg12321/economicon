// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// A save, a replay or an order from another player is bytes from anyone. Whatever they are, a read either
// gives a value or refuses with the format exception: it never fails any other way, never runs on without
// end, and never takes memory by what the bytes claim rather than by how many of them there are. The inputs
// are in FuzzInputs; a failure prints its bytes and the seed that makes them again.
//
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class ByteFormatFuzzTests
{
    // A read, in the fast tier: with eighteen reads, 9,000 cases at every check.
    private const int FastCases = 500;

    // A read, in the slow tier: 1,800,000 cases in all, in a few seconds.
    private const int SlowCases = 100_000;

    // What one case may allocate. Whatever the input: a refusal's exception, message and stack trace, about
    // 1 KB, or 2 KB when the message quotes an ID. By the input's length: the text a value holds, two bytes
    // a character and at most twice over (an ID keeps its pack and its name beside its text), or a list no
    // larger than the bytes its elements were read from. The most seen was about 3 KB, for a record of some
    // 280 bytes (work/m2-binary-format/progress.md, T4).
    private const int BytesAllocatedWhateverTheInput = 4 * 1024;
    private const int BytesAllocatedPerInputByte = 4;

    // A read of a few hundred bytes takes microseconds. Ten seconds is a read that does not end, however
    // busy the machine is.
    private static readonly TimeSpan CaseTimeLimit = TimeSpan.FromSeconds(10);

    [TestCaseSource(typeof(FuzzedRead), nameof(FuzzedRead.All))]
    public void Read_OfRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory(FuzzedRead read) =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(read, FastCases);

    [TestCaseSource(typeof(FuzzedRead), nameof(FuzzedRead.All))]
    [Category("Slow")]
    public void Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory(FuzzedRead read) =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(read, SlowCases);

    private static void AssertEveryCaseIsRefusedOrReadWithinItsBounds(FuzzedRead read, int cases)
    {
        var readWhole = 0;

        // One thread: a case's allocation is counted on the thread that runs it, with no other case beside it.
        FuzzInputs.Of(read).Sample(
            input => readWhole += IsReadWholeWithinItsBounds(read, input) ? 1 : 0,
            iter: cases,
            threads: 1,
            print: Hex);

        // Refusing at the first length proves little about what comes after it, so a share of the inputs must
        // be read to their end: about one in eight of a record's are, and one in twenty is far enough under
        // that to hold on every draw.
        Assert.That(readWhole, Is.GreaterThan(cases / 20));
    }

    // Whether the input was read whole rather than refused. A case fails the sample by throwing, which is
    // how the sample reports it beside the input and its seed: whatever the read threw that is not the format
    // exception leaves through here as it is, and a case over its time or its memory says which and by how
    // much. Thrown, not asserted: an assertion would be recorded again for every smaller input the sample
    // tries on the way to the simplest one.
    private static bool IsReadWholeWithinItsBounds(FuzzedRead read, byte[] input)
    {
        // On another thread, so a read that never returns fails its case instead of stopping the run.
        var reading = Task.Run(() => ReadTwice(read, input));
        if (Task.WaitAny([reading], CaseTimeLimit) < 0)
        {
            throw new AssertionException(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading {read.Name} from {input.Length} bytes did not end within {CaseTimeLimit.TotalSeconds} s."));
        }

        var (allocated, readWhole) = reading.GetAwaiter().GetResult();
        var bound = BytesAllocatedWhateverTheInput + (BytesAllocatedPerInputByte * input.Length);
        if (allocated > bound)
        {
            throw new AssertionException(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading {read.Name} from {input.Length} bytes allocated {allocated} B, over its bound of {bound} B."));
        }

        return readWhole;
    }

    // Once to warm up, so the first refusal's one-off work is not counted against its input, and once measured.
    private static (long Allocated, bool ReadWhole) ReadTwice(FuzzedRead read, byte[] input)
    {
        // Whatever is read is written again in as many bytes, so the writer has room for all of it.
        var copy = new ByteWriter(input.Length);
        var readWhole = false;

        var allocated = Allocation.Measure(
            warmUpRuns: 1,
            measuredRuns: 1,
            _ =>
            {
                copy.Clear();
                try
                {
                    var reader = new ByteReader(input);
                    read.Copy(ref reader, "value", copy);
                    readWhole = true;
                }
                catch (ByteFormatException)
                {
                    readWhole = false;
                }
            });

        return (allocated, readWhole);
    }

    private static string Hex(byte[] bytes) =>
        string.Create(CultureInfo.InvariantCulture, $"{bytes.Length} bytes: {Convert.ToHexString(bytes)}");
}
