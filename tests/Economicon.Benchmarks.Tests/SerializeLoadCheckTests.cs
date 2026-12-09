// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Benchmarks.Tests;

// What CI's NativeAOT job runs of the byte format: the generated writer and reader of serialize-load's
// record, in the native build games ship as. The job compares what the native program prints with the golden
// file below, so this test and that step hold the regular build and the native one to the same bytes.
// Apart from the fixtures that run in parallel: this one measures allocation.
[NonParallelizable]
public class SerializeLoadCheckTests
{
    [Test]
    public void SampleBytes_OfTheDefaultRecordAndOneCountingUp_AreTheBytesOfTheGoldenFile() =>
        Golden.Verify(SerializeLoadCheck.SampleBytes(), "SerializeLoad.Sample");

    [Test]
    public void BytesAllocatedBy_TheMeasuredTicks_IsNone() =>
        Assert.That(SerializeLoadCheck.BytesAllocatedBy(new SerializeLoad(), warmUpTicks: 2, measuredTicks: 8), Is.Zero);

    [Test]
    public void Run_PrintsTheSampleBytesAndNothingElseOnStandardOutput_AndExitsZero()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = SerializeLoadCheck.Run(output, error);

        // Standard output is what the job compares with the golden file byte for byte, so what the run has
        // to say to a reader of the job's log goes to standard error.
        Assert.That(output.ToString(), Is.EqualTo(SerializeLoadCheck.SampleBytes()));
        Assert.That(
            error.ToString(),
            Is.EqualTo("serialize-load: 1100000 records read back as written; 0 B allocated on the tick's thread "
                + "over the last 1000 ticks\n"));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void ExitCodeFor_AByteAllocatedOnTheTicksThread_IsNotZero()
    {
        Assert.That(SerializeLoadCheck.ExitCodeFor(threadBytes: 1), Is.Not.Zero);
        Assert.That(SerializeLoadCheck.ExitCodeFor(threadBytes: 0), Is.Zero);
    }
}
