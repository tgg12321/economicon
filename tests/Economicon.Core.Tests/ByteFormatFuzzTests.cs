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
