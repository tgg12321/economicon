// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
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
    // A read, in the fast tier: with nineteen reads, 9,500 cases at every check.
    private const int FastCases = 500;

    // A read, in the slow tier: 1,900,000 cases in all, in a few seconds.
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

    // How often the test looks at how long the case in hand has been running.
    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromMilliseconds(100);

    [TestCaseSource(typeof(FuzzedRead), nameof(FuzzedRead.All))]
    public void Read_OfRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory(FuzzedRead read) =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(read, FastCases);

    [TestCaseSource(typeof(FuzzedRead), nameof(FuzzedRead.All))]
    [Category("Slow")]
    public void Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory(FuzzedRead read) =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(read, SlowCases);

    [Test]
    public void Read_RecordWithDamagedId_IsRefusedOrReadWithinItsMemory()
    {
        byte[] input =
        [
            0x34, 0x06, 0x00, 0x00, 0x00, 0x2A, 0xC3, 0x93, 0xE9, 0xA7, 0xB5, 0xED, 0x08, 0xE2,
            0x05, 0x00, 0x00, 0x00, 0xA8, 0x52, 0x5F, 0x2D, 0x68, 0xB1, 0x39, 0x1E, 0x1E, 0xA6,
            0xF2, 0x07, 0x00, 0x00, 0x00, 0xA8, 0xBF, 0x95, 0x48, 0x87, 0xBE, 0x1B, 0x77, 0x61,
            0x6A, 0xF3, 0x02, 0x00, 0x00, 0x00, 0xA2, 0x07, 0x06, 0xDE, 0x74, 0x53, 0x7E, 0xFF,
            0x93, 0x6C, 0xF9, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x45, 0xBF, 0x84, 0x37, 0x64, 0x69,
            0x75, 0x34, 0x80, 0x00, 0x00, 0x00, 0x67, 0x2D, 0x6F, 0x63, 0x6A, 0x33, 0x38, 0x67,
            0x32, 0x63, 0x3A, 0x6B, 0x2D, 0x6D, 0x6C, 0x32, 0x73, 0x38, 0x6C, 0x63, 0x35, 0x76,
            0x79, 0x6D, 0x79, 0x5F, 0x62, 0x74, 0x74, 0x35, 0xA7, 0xF3, 0x79, 0xED, 0x1F, 0x9E,
            0x52, 0xD4, 0xFF, 0xFF, 0xFF, 0xFF, 0x3C, 0x29, 0xE1, 0xB2, 0x7C, 0xF9, 0x00, 0x00,
            0x00, 0x00, 0x84, 0x96, 0xE2, 0xE4, 0xEA, 0x12, 0x05, 0x00, 0xFF, 0xFF, 0xFF, 0xFF,
            0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x7F, 0xFF,
            0xFF, 0xFF, 0x7F, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x7F, 0xFF, 0xFF, 0xFF,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x7F, 0x00, 0xFD, 0xCE, 0x10, 0xC9,
            0xFF, 0x82, 0x08, 0xB7, 0x80, 0xEB, 0x30, 0x92, 0x03, 0x24, 0xFA, 0x83, 0xB7, 0x47,
            0x80, 0xFC, 0x8E, 0x88, 0x2C, 0xFF, 0x68, 0x97, 0x1B, 0x18, 0x73, 0x09, 0x01, 0xD3,
        ];
        var read = FuzzedRead.All()
            .Select(static test => (FuzzedRead)test.Arguments[0]!)
            .Single(static read => string.Equals(read.Name, "Record", StringComparison.Ordinal));

        Assert.DoesNotThrow(() => IsReadWholeWithinItsMemory(read, input));
    }

    private static void AssertEveryCaseIsRefusedOrReadWithinItsBounds(FuzzedRead read, int cases)
    {
        var readWhole = 0;
        CaseInHand? inHand = null;

        // The whole sample on one thread of its own. One thread, because a case's allocation is counted on
        // the thread that runs it, with no other case beside it. Its own, and not one borrowed for each case,
        // because a read that never returns must stop that thread and not the test, and because on a busy
        // machine a thread handed over ten thousand times is ten thousand waits for a turn.
        var sampling = Task.Factory.StartNew(
            () => FuzzInputs.Of(read).Sample(
                input =>
                {
                    Volatile.Write(ref inHand, new CaseInHand(input, Stopwatch.GetTimestamp()));
                    readWhole += IsReadWholeWithinItsMemory(read, input) ? 1 : 0;
                    Volatile.Write(ref inHand, null);
                },
                iter: cases,
                threads: 1,
                print: Hex),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        while (Task.WaitAny([sampling], TimeBetweenLooks) < 0)
        {
            AssertIsWithinItsTime(read, Volatile.Read(ref inHand));
        }

        // Whatever failed a case comes out here, with the input and the seed.
        sampling.GetAwaiter().GetResult();

        // Refusing at the first length proves little about what comes after it, so a share of the inputs must
        // be read to their end: about one in eight of a record's are, and one in twenty is far enough under
        // that to hold on every draw.
        Assert.That(readWhole, Is.GreaterThan(cases / 20));
    }

    // The sample cannot report a case that never ends, so the test does, with the input to run it again.
    private static void AssertIsWithinItsTime(FuzzedRead read, CaseInHand? inHand)
    {
        if (inHand is not null && Stopwatch.GetElapsedTime(inHand.StartedAt) > CaseTimeLimit)
        {
            Assert.Fail(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading {read.Name} did not end within {CaseTimeLimit.TotalSeconds} s. Its input: {Hex(inHand.Input)}"));
        }
    }

    // Whether the input was read whole rather than refused. A case fails the sample by throwing, which is
    // how the sample reports it beside the input and its seed: whatever the read threw that is not the format
    // exception leaves through here as it is, and a case over its memory says by how much. Thrown, not
    // asserted: an assertion would be recorded again for every smaller input the sample tries on the way to
    // the simplest one.
    private static bool IsReadWholeWithinItsMemory(FuzzedRead read, byte[] input)
    {
        // Whatever is read is written again in as many bytes, so the writer has room for all of it.
        var copy = new ByteWriter(input.Length);
        var readWhole = false;

        // Once to warm up, so a first refusal's one-off work is not counted against its input, and once
        // measured.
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

        var bound = BytesAllocatedWhateverTheInput + (BytesAllocatedPerInputByte * input.Length);
        if (allocated > bound)
        {
            throw new AssertionException(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading {read.Name} from {input.Length} bytes allocated {allocated} B, over its bound of {bound} B."));
        }

        return readWhole;
    }

    private static string Hex(byte[] bytes) =>
        string.Create(CultureInfo.InvariantCulture, $"{bytes.Length} bytes: {Convert.ToHexString(bytes)}");

    // The input being read now and when its read began.
    private sealed record CaseInHand(byte[] Input, long StartedAt);
}
