// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Cli;
using Economicon.Core;

namespace Economicon.Benchmarks;

/// <summary>
/// Runs the byte format's generated code the way CI's NativeAOT job does: ticks of <c>serialize-load</c>, each
/// of which throws unless every record it reads back equals the one it wrote, and the bytes of two fixed
/// records on standard output, which the job compares with the golden file a test holds the regular build to.
/// No time is judged: a shared runner's ticks are too noisy, and <c>econ bench</c> judges it on the owner's PC.
/// </summary>
public static class SerializeLoadCheck
{
    // Every tick runs the same code, so a hundred of them show a byte any tick allocates, and the whole run
    // stays inside the fast tests' second in a Debug build on a hosted runner, where 1,100 ticks took up to
    // 2.2 s (CI run 48317408154).
    private const int WarmUpTicks = 10;
    private const int MeasuredTicks = 100;

    // Exit codes, design section 9.
    private const int Ok = 0;
    private const int Failed = 1;

    // A record whose bytes count up from 01, so the golden line shows each member where the declaration puts
    // it, low byte first. The subject is the entity 0x18171615#0x1c1b1a19, which only its text can make here.
    private static readonly SerializeLoadRecord CountingUp = new(
        CommandType: 0x0403_0201,
        Player: 0x0807_0605,
        TargetTick: 0x100F_0E0D_0C0B_0A09,
        Sequence: 0x1413_1211,
        new SerializeLoadPayload(
            Subject: EntityId.Parse("404166165#471538201"),
            Price: Fixed64.FromRaw(0x2423_2221_201F_1E1D),
            Quantity: 0x2C2B_2A29_2827_2625,
            Option: 0x302F_2E2D,
            Flags: 0x3433_3231));

    /// <summary>
    /// Runs the ticks, says what they did on <paramref name="error"/> and prints the sample's bytes, and
    /// nothing else, on <paramref name="output"/>. A record read back wrong ends the run with the tick's own
    /// exception; an allocated byte is the exit code.
    /// </summary>
    public static int Run(TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        var load = new SerializeLoad();
        var threadBytes = BytesAllocatedBy(load, WarmUpTicks, MeasuredTicks);

        // '\n' and not the machine's line end, here and in the sample: the job compares bytes.
        error.Write(string.Create(
            CultureInfo.InvariantCulture,
            $"serialize-load: {load.RecordsReadBack} records read back as written; {threadBytes} B allocated on the tick's thread over the last {MeasuredTicks} ticks\n"));
        output.Write(SampleBytes());
        return ExitCodeFor(threadBytes);
    }

    /// <summary>What a run's exit code is: a byte allocated on the tick's thread fails it.</summary>
    public static int ExitCodeFor(long threadBytes) => threadBytes == 0 ? Ok : Failed;

    /// <summary>
    /// The bytes the thread allocated over <paramref name="measuredTicks"/> ticks of <paramref name="load"/>,
    /// after <paramref name="warmUpTicks"/> that are not counted: the first tick grows the load's buffer.
    /// </summary>
    public static long BytesAllocatedBy(SerializeLoad load, int warmUpTicks, int measuredTicks)
    {
        ArgumentNullException.ThrowIfNull(load);

        for (var tick = 0; tick < warmUpTicks; tick++)
        {
            load.RunTick(tick);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 0; tick < measuredTicks; tick++)
        {
            load.RunTick(warmUpTicks + tick);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    /// <summary>
    /// The default record and one whose bytes count up from 01, a line each in the form of the engine's
    /// other golden files: what it is, then its bytes in hex.
    /// </summary>
    public static string SampleBytes()
    {
        var lines = new StringBuilder();
        AppendLine(lines, "default", default);
        AppendLine(lines, "bytes counting up from 01 (the subject is 0x18171615#0x1c1b1a19)", CountingUp);
        return lines.ToString();
    }

    private static void AppendLine(StringBuilder lines, string label, SerializeLoadRecord record)
    {
        var writer = new ByteWriter(ByteLimits.DefaultTextBytes);
        SerializeLoadRecord.Write(writer, in record);

        lines.Append(nameof(SerializeLoadRecord)).Append(' ').Append(label).Append(':');
        foreach (var one in writer.Written)
        {
            lines.Append(' ').Append(one.ToString("x2", CultureInfo.InvariantCulture));
        }

        lines.Append('\n');
    }
}
