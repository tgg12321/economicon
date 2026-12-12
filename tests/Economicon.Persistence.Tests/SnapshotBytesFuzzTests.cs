// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CsCheck;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A snapshot's bytes come out of a save, a replay or another player, which is untrusted input (design
/// section 8). Whatever the bytes are, reading one gives a saved world or refuses with
/// <see cref="ByteFormatException"/>: it never fails any other way, never runs on without end, and never
/// takes memory by what the bytes claim rather than by the limits its caller passed.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class SnapshotBytesFuzzTests
{
    private const int FastCases = 300;

    private const int SlowCases = 100_000;

    /// <summary>The limits every case is read under: small, so what a case may take is small.</summary>
    private const int MaxChunkBytes = 1024;
    private const int MaxUncompressedBytes = 4 * 1024;

    private const int MostRandomBytes = 400;

    private const int MostBytesAddedOrLost = 4;

    private const int BitsInAByte = 8;

    /// <summary>The chunk sizes the snapshots the damaged inputs start from are written at.</summary>
    private static readonly int[] ChunkSizes = [64, 128, 1024];

    // Neither an edge nor a damage: the input is left as the writer gave it.
    private const int LeaveItWhole = -1;

    // A bit flipped, the end cut off, bytes added, bytes lost.
    private const int Damages = 4;

    // Bytes of no meaning almost never get past the version, so they are one input in four and the rest
    // start from a snapshot the writer gave.
    private const int RandomShare = 1;
    private const int DamagedShare = 3;

    /// <summary>
    /// What one case may allocate. It is set by the limits above and not by the input's length, which is
    /// the point: a chunk may claim up to <see cref="MaxChunkBytes"/> uncompressed bytes and a snapshot up
    /// to <see cref="MaxUncompressedBytes"/>, so the room a case takes for them is capped there however
    /// many bytes the input has, and what the state read out of those bytes then costs (the ID table's
    /// arrays, lookups and the strings of every ID) is capped with it. The rest is the reader itself, its
    /// decompressor, the list of chunk sizes and a refusal's exception, message and stack trace.
    /// </summary>
    private const int BytesACaseMayAllocate = 192 * 1024;

    // Reading a snapshot of a few hundred bytes takes microseconds. Ten seconds is a read that does not
    // end, however busy the machine is.
    private static readonly TimeSpan CaseTimeLimit = TimeSpan.FromSeconds(10);

    // How often the test looks at how long the case in hand has been running.
    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromMilliseconds(100);

    // What a length, a count or a version is set to: the values where a width, a sign or a limit turns.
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
        MaxChunkBytes,
        MaxChunkBytes + 1,
        MaxUncompressedBytes,
        MaxUncompressedBytes + 1,
    ];

    // The snapshots the damaged inputs start from, written once: a world of every store kind, at chunk
    // sizes that make one chunk, a few and many. Building a world for each of 100,000 cases would take
    // minutes and prove nothing more.
    private static readonly byte[][] Written = WrittenSnapshots();

    private static readonly Gen<int> AnyPrefixEdge =
        Gen.Frequency((1, Gen.Const(LeaveItWhole)), (1, Gen.Int[0, PrefixEdges.Length - 1]));

    private static readonly Gen<int> AnyDamage =
        Gen.Frequency((1, Gen.Const(LeaveItWhole)), (2, Gen.Int[0, Damages - 1]));

    [Test]
    public void ReadFrom_RandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(FastCases);

    [Test]
    [Category("Slow")]
    public void ReadFrom_ManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory() =>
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

        // Refusing at the version proves little about what comes after it, so a share of the inputs must be
        // read whole: three in four start from a snapshot the writer gave, and a twentieth is far enough
        // under that to hold on every draw.
        Assert.That(readWhole, Is.GreaterThan(cases / 20));
    }

    // The sample cannot report a case that never ends, so the test does, with the input to run it again.
    private static void AssertIsWithinItsTime(CaseInHand? inHand)
    {
        if (inHand is not null && Stopwatch.GetElapsedTime(inHand.StartedAt) > CaseTimeLimit)
        {
            Assert.Fail(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading a snapshot did not end within {CaseTimeLimit.TotalSeconds} s. Its input: {Hex(inHand.Input)}"));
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
                    _ = WrittenSnapshot.ReadBack(input, MaxChunkBytes, MaxUncompressedBytes);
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

        if (allocated > BytesACaseMayAllocate)
        {
            throw new AssertionException(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading a snapshot of {input.Length} bytes allocated {allocated} B, over its bound of {BytesACaseMayAllocate} B."));
        }

        return readWhole;
    }

    private static Gen<byte[]> Inputs() => Gen.Frequency(
        (RandomShare, Gen.Byte.Array[0, MostRandomBytes]),
        (DamagedShare, Damaged()));

    /// <summary>
    /// A snapshot the writer gave, with one of its four-byte numbers set to an edge, or not, and then with
    /// a bit flipped, its end cut off, bytes added or bytes lost, or none of these.
    /// </summary>
    private static Gen<byte[]> Damaged() => Gen.Select(
        Gen.Int[0, Written.Length - 1].Select(static which => Written[which]),
        AnyPrefixEdge,
        Gen.Int[0, int.MaxValue],
        AnyDamage,
        Gen.Int[0, int.MaxValue],
        Gen.Byte.Array[1, MostBytesAddedOrLost],
        static (bytes, edge, where, damage, at, with) => Damage(WithANumberAtAnEdge(bytes, edge, where), damage, at, with));

    private static byte[][] WrittenSnapshots()
    {
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        world.Advance();
        world.Advance();
        return [.. ChunkSizes.Select(chunk => WrittenSnapshot.BytesOf(world, chunk))];
    }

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

    // The case that allocated most, so a run says how much room the bound above really leaves.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct WorstCase(long Bytes, int InputLength);
}
