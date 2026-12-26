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
/// What the fuzz runs over untrusted bytes share (design section 8): the inputs, which are bytes of no
/// meaning at all or bytes a writer gave with a number set to an edge and a damage done to them, and the
/// sample that holds every case to its time and its memory and lets nothing but
/// <see cref="ByteFormatException"/> through.
/// </summary>
internal static class Fuzzing
{
    /// <summary>How many cases a fast-tier run draws: a sample, inside the gate's seconds.</summary>
    internal const int FastCases = 300;

    /// <summary>How many cases a slow-tier run draws, as the goal asks for.</summary>
    internal const int SlowCases = 100_000;

    // Neither an edge nor a damage: the input is left as the writer gave it.
    private const int LeaveItWhole = -1;

    // A bit flipped, the end cut off, bytes added, bytes lost.
    private const int Damages = 4;

    private const int MostBytesAddedOrLost = 4;

    private const int BitsInAByte = 8;

    // Bytes of no meaning almost never get past the first numbers, so they are one input in four and the
    // rest start from bytes a writer gave.
    private const int RandomShare = 1;
    private const int DamagedShare = 3;

    // Reading a few hundred bytes takes microseconds. Ten seconds is a read that does not end, however busy
    // the machine is.
    private static readonly TimeSpan CaseTimeLimit = TimeSpan.FromSeconds(10);

    // How often a run looks at how long the case in hand has been running.
    /// <summary>How many readings over its bound a read is given before it is believed to be over it.</summary>
    private const int MostReadings = 5;

    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromMilliseconds(100);

    private static readonly Gen<int> AnyDamage =
        Gen.Frequency((1, Gen.Const(LeaveItWhole)), (2, Gen.Int[0, Damages - 1]));

    /// <summary>
    /// Bytes of no meaning, up to <paramref name="mostRandomBytes"/> of them, or one of
    /// <paramref name="written"/> damaged.
    /// </summary>
    internal static Gen<byte[]> RandomOrDamaged(byte[][] written, uint[] prefixEdges, int mostRandomBytes) =>
        Gen.Frequency(
            (RandomShare, Gen.Byte.Array[0, mostRandomBytes]),
            (DamagedShare, Damaged(written, prefixEdges)));

    /// <summary>
    /// One of <paramref name="written"/>, with one of its four-byte numbers set to an edge of
    /// <paramref name="prefixEdges"/>, or not, and then with a bit flipped, its end cut off, bytes added or
    /// bytes lost, or none of these.
    /// </summary>
    internal static Gen<byte[]> Damaged(byte[][] written, uint[] prefixEdges) => Gen.Select(
        Gen.Int[0, written.Length - 1].Select(which => written[which]),
        Gen.Frequency((1, Gen.Const(LeaveItWhole)), (1, Gen.Int[0, prefixEdges.Length - 1])),
        Gen.Int[0, int.MaxValue],
        AnyDamage,
        Gen.Int[0, int.MaxValue],
        Gen.Byte.Array[1, MostBytesAddedOrLost],
        (bytes, edge, where, damage, at, with) =>
            Damage(WithANumberAtAnEdge(bytes, prefixEdges, edge, where), damage, at, with));

    /// <summary>
    /// Draws <paramref name="cases"/> inputs, hands each to <paramref name="read"/>, and fails the test
    /// unless every one of them was read whole or refused with <see cref="ByteFormatException"/>, within
    /// <see cref="CaseTimeLimit"/> and within <paramref name="bytesACaseMayAllocate"/>. Whatever fails comes
    /// out with the input that caused it and the seed to run it again.
    /// </summary>
    /// <param name="inputs">The bytes each case is read from.</param>
    /// <param name="cases">How many cases to draw.</param>
    /// <param name="bytesACaseMayAllocate">What one read may allocate, set by the limits it reads under.</param>
    /// <param name="reading">What is being read, as a refusal message names it ("a save").</param>
    /// <param name="read">Reads the input, and throws <see cref="ByteFormatException"/> to refuse it.</param>
    internal static void AssertEveryCaseIsRefusedOrReadWithinItsBounds(
        Gen<byte[]> inputs, int cases, long bytesACaseMayAllocate, string reading, Action<byte[]> read)
    {
        var readWhole = 0;
        var worst = new WorstCase(0, 0);
        CaseInHand? inHand = null;

        // The whole sample on one thread of its own. One thread, because a case's allocation is counted on
        // the thread that runs it, with no other case beside it. Its own, and not one borrowed for each
        // case, because a read that never returns must stop that thread and not the test.
        var sampling = Task.Factory.StartNew(
            () => inputs.Sample(
                input =>
                {
                    Volatile.Write(ref inHand, new CaseInHand(input, Stopwatch.GetTimestamp()));
                    readWhole += IsReadWithinItsMemory(input, bytesACaseMayAllocate, reading, read, ref worst)
                        ? 1
                        : 0;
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
            AssertIsWithinItsTime(Volatile.Read(ref inHand), reading);
        }

        // Whatever failed a case comes out here, with the input and the seed.
        sampling.GetAwaiter().GetResult();

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{cases} cases, {readWhole} read whole; the most allocated was {worst.Bytes} B, on {worst.InputLength} bytes of input"));

        // Refusing at the first numbers proves little about what comes after them, so a share of the inputs
        // must be read whole: three in four start from bytes a writer gave, and a twentieth is far enough
        // under that to hold on every draw.
        Assert.That(readWhole, Is.GreaterThan(cases / 20), "the cases that were read whole");
    }

    // The sample cannot report a case that never ends, so the run does, with the input to run it again.
    private static void AssertIsWithinItsTime(CaseInHand? inHand, string reading)
    {
        if (inHand is not null && Stopwatch.GetElapsedTime(inHand.StartedAt) > CaseTimeLimit)
        {
            Assert.Fail(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading {reading} did not end within {CaseTimeLimit.TotalSeconds} s. Its input: {Hex(inHand.Input)}"));
        }
    }

    /// <summary>
    /// The fewest bytes <paramref name="measureOneRead"/> counted, counted again while every reading came out
    /// over <paramref name="bound"/>, <see cref="MostReadings"/> times at most.
    /// </summary>
    /// <remarks>
    /// A Gen2 collection trims the shared <see cref="System.Buffers.ArrayPool{T}"/> while the machine's
    /// memory is under load, which is what a nested gate run and a game on the same PC do. A read whose copy
    /// chunk is no longer in the pool is then charged the 131,096 bytes its rent costs, though the read before
    /// it had taken the same chunk and given it back: 133,128 B measured against a bound of 65,536 on a save
    /// of three bytes, and 134,016 B against one of 8,192 on a bundle (adversary round 1, finding 2). The pool
    /// holds the chunk again by the next reading, because the one before gave it back, so only a read that is
    /// truly over its bound is over it on every one. Two readings were too few on a PC with 87% of its
    /// processors in use. A forced collection does not settle this: the pool
    /// trims by memory pressure and by how long a buffer has lain unused, so a collection on an idle machine
    /// leaves the chunk where it is (measured in this worktree, work/m2-saves/progress.md, T12).
    /// </remarks>
    internal static long BytesOneReadAllocates(long bound, Func<long> measureOneRead)
    {
        var fewest = measureOneRead();
        for (var readings = 1; fewest > bound && readings < MostReadings; readings++)
        {
            fewest = Math.Min(fewest, measureOneRead());
        }

        return fewest;
    }

    // Whether the input was read whole rather than refused. A case fails the sample by throwing, which is
    // how the sample reports it beside the input and its seed: whatever the read threw that is not the
    // format exception leaves through here as it is, and a case over its memory says by how much.
    private static bool IsReadWithinItsMemory(
        byte[] input, long bytesACaseMayAllocate, string reading, Action<byte[]> read, ref WorstCase worst)
    {
        var readWhole = false;

        // Once to warm up, so a first refusal's one-off work is not counted against its input, and once
        // measured. A reading over the bound is taken again before it is believed, for the reason
        // BytesOneReadAllocates gives.
        var allocated = BytesOneReadAllocates(
            bytesACaseMayAllocate,
            () => Allocation.Measure(
                warmUpRuns: 1,
                measuredRuns: 1,
                _ =>
                {
                    try
                    {
                        read(input);
                        readWhole = true;
                    }
                    catch (ByteFormatException)
                    {
                        readWhole = false;
                    }
                }));

        if (allocated > worst.Bytes)
        {
            worst = new WorstCase(allocated, input.Length);
        }

        if (allocated > bytesACaseMayAllocate)
        {
            throw new AssertionException(string.Create(
                CultureInfo.InvariantCulture,
                $"Reading {reading} of {input.Length} bytes allocated {allocated} B at the fewest "
                + $"of {MostReadings} readings, over its bound of {bytesACaseMayAllocate} B."));
        }

        return readWhole;
    }

    // The number at a drawn four-byte boundary set to an edge, or the bytes as they were.
    private static byte[] WithANumberAtAnEdge(byte[] bytes, uint[] prefixEdges, int edge, int where)
    {
        var numbers = bytes.Length / sizeof(uint);
        if (edge == LeaveItWhole || numbers == 0)
        {
            return bytes;
        }

        var changed = bytes.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(
            changed.AsSpan((where % numbers) * sizeof(uint)),
            prefixEdges[edge]);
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

    // The case that allocated most, so a run says how much room its bound really leaves.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct WorstCase(long Bytes, int InputLength);
}
