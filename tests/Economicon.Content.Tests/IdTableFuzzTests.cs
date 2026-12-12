// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CsCheck;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// An ID table comes out of a save, a replay or another player, which is untrusted input (design section 8).
/// Whatever the bytes are, reading one either gives a table or refuses with
/// <see cref="ByteFormatException"/>: it never fails any other way, never runs on without end, and never
/// takes memory by what the bytes claim rather than by how many of them there are.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class IdTableFuzzTests
{
    private const int FastCases = 300;

    private const int SlowCases = 100_000;

    private const int MaxSections = 8;

    private const int MaxEntries = 64;

    private const int MostRandomBytes = 200;

    // Room for the largest table the names below make, three sections of seven entries, which is about 830
    // bytes: a drawn table is never refused by the writer's own limit.
    private const int MostTableBytes = 4 * 1024;

    private const int MostBytesAddedOrLost = 4;

    private const int BitsInAByte = 8;

    // Neither an edge nor a damage: the input is left as the writer gave it.
    private const int LeaveItWhole = -1;

    // A bit flipped, the end cut off, bytes added, bytes lost.
    private const int Damages = 4;

    // Bytes of no meaning almost never get past a length, so they are one input in four and the rest start
    // from a table the writer gave.
    private const int RandomShare = 1;
    private const int DamagedShare = 3;

    // What one case may allocate. Whatever the input: a refusal's exception, message and stack trace, about
    // 2 KB where the message quotes two IDs. By the input's length: the arrays, the name lookup and the
    // repeated-name set of each section, and three strings for every ID read (its text, its pack and its
    // name), which came to 13 bytes an input byte at the worst of 100,000 cases - 9,264 B on 695 bytes of
    // input (work/m2-snapshots/progress.md, T2). The bound is about twice that, so a refusal's message
    // growing a little does not fail the run while memory taken by what the bytes claim still does.
    private const int BytesAllocatedWhateverTheInput = 4 * 1024;
    private const int BytesAllocatedPerInputByte = 24;

    // Reading a table of a few hundred bytes takes microseconds. Ten seconds is a read that does not end,
    // however busy the machine is.
    private static readonly TimeSpan CaseTimeLimit = TimeSpan.FromSeconds(10);

    // How often the test looks at how long the case in hand has been running.
    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromMilliseconds(100);

    // What a length or a count is set to: the values where a width, a sign or a limit turns.
    private static readonly uint[] PrefixEdges =
    [
        0,
        1,
        2,
        0x7F,
        0x80,
        0xFF,
        0x100,
        0xFFFF,
        0x1_0000,
        int.MaxValue - 1,
        int.MaxValue,
        0x8000_0000,
        uint.MaxValue,
        NamespacedId.MaxLength,
        NamespacedId.MaxLength + 1,
        MaxSections,
        MaxSections + 1,
        MaxEntries,
        MaxEntries + 1,
    ];

    // As often left alone as set to an edge, and left whole one time in three, so that a share of the
    // inputs are still tables the reader takes and the rest carry one or two changes.
    private static readonly Gen<int> AnyPrefixEdge =
        Gen.Frequency((1, Gen.Const(LeaveItWhole)), (1, Gen.Int[0, PrefixEdges.Length - 1]));

    private static readonly Gen<int> AnyDamage =
        Gen.Frequency((1, Gen.Const(LeaveItWhole)), (2, Gen.Int[0, Damages - 1]));

    // The names a drawn table is made of: two sections the engine uses and one a mod might, and names short
    // and long, so a drawn length stands a chance of being the true one.
    private static readonly NamespacedId[] Sections =
        [IdTable.StoreSection, IdTable.ContentSection, new NamespacedId("mod:things")];

    private static readonly NamespacedId[] Names =
    [
        new("a:b"),
        new("engine:stores"),
        new("engine:core-load-level"),
        new("base:grain"),
        new("mod:widget"),
        new("mod:widget-2"),
        new("base:" + new string('z', 123)),
    ];

    [Test]
    public void Read_OfRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(FastCases);

    [Test]
    [Category("Slow")]
    public void Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(SlowCases);

    private static void AssertEveryCaseIsRefusedOrReadWithinItsBounds(int cases)
    {
        var readWhole = 0;
        var worst = new WorstCase(0, 0);
        CaseInHand? inHand = null;

        // The whole sample on one thread of its own. One thread, because a case's allocation is counted on
        // the thread that runs it, with no other case beside it. Its own, and not one borrowed for each
        // case, because a read that never returns must stop that thread and not the test.
        var sampling = Task.Factory.StartNew(
            () => Inputs().Sample(
                input =>
                {
                    Volatile.Write(ref inHand, new CaseInHand(input, Stopwatch.GetTimestamp()));
                    readWhole += IsReadWithinItsMemory(input, ref worst) ? 1 : 0;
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
            AssertIsWithinItsTime(Volatile.Read(ref inHand));
        }

        // Whatever failed a case comes out here, with the input and the seed.
        sampling.GetAwaiter().GetResult();

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{cases} cases, {readWhole} read whole; the most allocated was {worst.Bytes} B, on {worst.InputLength} bytes of input"));

        // Refusing at the first length proves little about what comes after it, so a share of the inputs
        // must be read whole: three in four start from a table the writer gave, and a twentieth is far
        // enough under that to hold on every draw.
        Assert.That(readWhole, Is.GreaterThan(cases / 20));
    }

    // The sample cannot report a case that never ends, so the test does, with the input to run it again.
    private static void AssertIsWithinItsTime(CaseInHand? inHand)
    {
        if (inHand is not null && Stopwatch.GetElapsedTime(inHand.StartedAt) > CaseTimeLimit)
        {
            Assert.Fail(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading an ID table did not end within {CaseTimeLimit.TotalSeconds} s. Its input: {Hex(inHand.Input)}"));
        }
    }

    // Whether the input was read whole rather than refused. A case fails the sample by throwing, which is
    // how the sample reports it beside the input and its seed: whatever the read threw that is not the
    // format exception leaves through here as it is, and a case over its memory says by how much.
    private static bool IsReadWithinItsMemory(byte[] input, ref WorstCase worst)
    {
        var readWhole = false;

        // Once to warm up, so a first refusal's one-off work is not counted against its input, and once
        // measured.
        var allocated = Allocation.Measure(
            warmUpRuns: 1,
            measuredRuns: 1,
            run =>
            {
                try
                {
                    var reader = new ByteReader(input);
                    _ = IdTable.Read(ref reader, MaxSections, MaxEntries);
                    readWhole = true;
                }
                catch (ByteFormatException)
                {
                    readWhole = false;
                }
            });

        if (allocated > worst.Bytes)
        {
            worst = new WorstCase(allocated, input.Length);
        }

        var bound = BytesAllocatedWhateverTheInput + (BytesAllocatedPerInputByte * input.Length);
        if (allocated > bound)
        {
            throw new AssertionException(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading an ID table of {input.Length} bytes allocated {allocated} B, over its bound of {bound} B."));
        }

        return readWhole;
    }

    private static Gen<byte[]> Inputs() => Gen.Frequency(
        (RandomShare, Gen.Byte.Array[0, MostRandomBytes]),
        (DamagedShare, Damaged()));

    /// <summary>
    /// A table the writer gave, with one of its four-byte numbers set to an edge, or not, and then with a
    /// bit flipped, its end cut off, bytes added or bytes lost, or none of these.
    /// </summary>
    private static Gen<byte[]> Damaged() => Gen.Select(
        Written(),
        AnyPrefixEdge,
        Gen.Int[0, int.MaxValue],
        AnyDamage,
        Gen.Int[0, int.MaxValue],
        Gen.Byte.Array[1, MostBytesAddedOrLost],
        static (bytes, edge, where, damage, at, with) => Damage(WithANumberAtAnEdge(bytes, edge, where), damage, at, with));

    /// <summary>The bytes of a table drawn from the names above: between none and three sections of entries.</summary>
    private static Gen<byte[]> Written() => Gen.Select(
        Gen.Int[0, Sections.Length],
        Gen.Int[0, Names.Length].Array[0, Sections.Length],
        static (sections, entries) =>
        {
            var builder = new IdTableBuilder();
            for (var section = 0; section < sections; section++)
            {
                var count = section < entries.Length ? entries[section] : 0;
                for (var entry = 0; entry < count; entry++)
                {
                    builder.Add(Sections[section], entry, Names[entry]);
                }
            }

            var writer = new ByteWriter(MostTableBytes);
            builder.Build().WriteBytes(writer);
            return writer.Written.ToArray();
        });

    // The number at a drawn four-byte boundary set to an edge, or the bytes as they were.
    private static byte[] WithANumberAtAnEdge(byte[] bytes, int edge, int where)
    {
        var numbers = bytes.Length / sizeof(uint);
        if (edge == LeaveItWhole || numbers == 0)
        {
            return bytes;
        }

        var changed = bytes.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(
            changed.AsSpan((where % numbers) * sizeof(uint)),
            PrefixEdges[edge]);
        return changed;
    }

    // A bit flipped, the end cut off, bytes added, bytes lost, or the bytes as they were.
    private static byte[] Damage(byte[] bytes, int damage, int at, byte[] with) => bytes.Length == 0
        ? bytes
        : damage switch
        {
            0 => [.. bytes[..(at % bytes.Length)], (byte)(bytes[at % bytes.Length] ^ (1 << (with[0] % BitsInAByte))), .. bytes[((at % bytes.Length) + 1)..]],
            1 => bytes[..(at % bytes.Length)],
            2 => [.. bytes[..(at % (bytes.Length + 1))], .. with, .. bytes[(at % (bytes.Length + 1))..]],
            3 => [.. bytes[..(at % bytes.Length)], .. bytes[int.Min((at % bytes.Length) + with.Length, bytes.Length)..]],
            _ => bytes,
        };

    private static string Hex(byte[] bytes) =>
        string.Create(CultureInfo.InvariantCulture, $"{bytes.Length} bytes: {Convert.ToHexString(bytes)}");

    // The input being read now and when its read began.
    private sealed record CaseInHand(byte[] Input, long StartedAt);

    // The case that allocated most, so a run says how much room the bounds above really leave.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct WorstCase(long Bytes, int InputLength);
}
