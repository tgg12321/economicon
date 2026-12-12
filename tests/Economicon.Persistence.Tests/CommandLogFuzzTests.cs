// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A command log off a disk is untrusted input: bytes of no meaning, or a log with a bit flipped, its end cut
/// off, or bytes added or lost. Whatever the bytes are, reading the log either gets its commands back or
/// refuses it with <see cref="ByteFormatException"/>: never another exception, and never a hang.
/// </summary>
/// <remarks>
/// A case writes a log of up to four commands, damages it, and reads it to its end. Any exception but
/// <see cref="ByteFormatException"/> comes out of the sample as a failure, and the test returning at all is
/// the proof that no log hung the reader.
/// </remarks>
public class CommandLogFuzzTests
{
    // A few thousand logs inside the gate's second for a fast test.
    private const int FastCases = 2_000;

    // The full size the goal asks for: a hundred thousand logs, in the slow tier.
    private const int SlowCases = 100_000;

    private const int MostRandomBytes = 64;
    private const int MostCommands = 4;
    private const int MostSlots = 4;
    private const int MostTicks = 8;

    // Bytes of no meaning hardly ever open as a command log, so they are one case in four and the rest start
    // from a log a run could have left behind.
    private const int RandomShare = 1;
    private const int LogShare = 3;

    [Test]
    public void ReadingARandomOrDamagedLog_RefusesItAsABadLogAndNothingElse() =>
        AssertEveryLogIsReadOrRefusedAsABadLog(FastCases);

    [Test]
    [Category("Slow")]
    public void ReadingManyRandomOrDamagedLogs_RefusesEachAsABadLogAndNothingElse() =>
        AssertEveryLogIsReadOrRefusedAsABadLog(SlowCases);

    private static void AssertEveryLogIsReadOrRefusedAsABadLog(int cases)
    {
        var refused = 0;
        var read = 0;

        Cases.Sample(
            bytes =>
            {
                try
                {
                    _ = Logs.CommandsIn(bytes);
                    read++;
                }
                catch (ByteFormatException)
                {
                    // The one refusal a log may raise. Anything else leaves the sample as a failure.
                    refused++;
                }
            },
            iter: cases,
            threads: 1,
            print: static bytes => string.Create(
                CultureInfo.InvariantCulture,
                $"{bytes.Length} bytes: {Convert.ToHexString(bytes)}"));

        Assert.Multiple(() =>
        {
            // Neither count is vacuous: bytes that read back and bytes that do not both happened.
            Assert.That(refused, Is.GreaterThan(cases / 50));
            Assert.That(read, Is.GreaterThan(cases / 50));
        });
    }

    private static Gen<byte[]> Cases =>
        Gen.Frequency(
            (RandomShare, Gen.Byte.Array[0, MostRandomBytes]),
            (LogShare, DamagedLogs));

    private static Gen<byte[]> DamagedLogs =>
        Gen.Select(
            Gen.Select(Gen.Long[0, MostTicks], Gen.Int[0, MostSlots], Gen.Long[0, MostCommands], Gen.Int[0, 1])
                .Array[0, MostCommands],
            MessageDamage.Any,
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MessageDamage.MostBytesAddedOrLost],
            static (commands, damage, where, with) => damage(Logs.BytesOf(commands), where, with));
}
