// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A command log is a file, so it is untrusted input however it was made: a log cut short by a crash, a byte
/// changed on the disk, bytes of something else entirely. Every one of them is refused with
/// <see cref="ByteFormatException"/>, never another exception and never a crash.
/// </summary>
public class BadCommandLogTests
{
    // One command of each type, so a log of this shape has a header and records to damage.
    private static readonly (long Tick, int Slot, long Sequence, int Type)[] TwoCommands =
        [(1, 0, 0, 0), (2, 1, 1, 1)];

    [Test]
    public void New_OfBytesThatDoNotOpenAsACommandLog_IsRefusedNamingTheBytesItWanted()
    {
        byte[] somethingElse = [0x7F, (byte)'E', (byte)'L', (byte)'F', 1, 2, 3, 4];

        var refusal = Assert.Throws<ByteFormatException>(() => _ = new CommandLogReader(somethingElse));

        Assert.That(refusal.Message, Does.Contain("45434D44").And.Contain("7F454C46"));
    }

    [Test]
    public void New_OfALogOfAVersionThisBuildDoesNotRead_IsRefusedNamingBothVersions()
    {
        var log = Logs.BytesOf(TwoCommands);
        log[Logs.VersionAt]++;

        var refusal = Assert.Throws<ByteFormatException>(() => _ = new CommandLogReader(log));

        Assert.That(refusal.Message, Does.Contain("version 2").And.Contain("version 1"));
    }

    [Test]
    public void New_OfALogWhoseHeaderSaysACommandCarriesNoPayloadBytes_IsRefused()
    {
        var log = Logs.BytesOf(TwoCommands);
        Logs.SetPayloadByteLimit(log, 0);

        var refusal = Assert.Throws<ByteFormatException>(() => _ = new CommandLogReader(log));

        Assert.That(refusal.Message, Does.Contain("at most 0 payload bytes"));
    }

    [Test]
    public void New_OfALogNamingOneCommandTypeTwice_IsRefusedBecauseNoRecordCouldSayWhichItIs()
    {
        var log = Logs.BytesOfTypes(Logs.Types[0], Logs.Types[0]);

        var refusal = Assert.Throws<ByteFormatException>(() => _ = new CommandLogReader(log));

        Assert.That(refusal.Message, Does.Contain("'play:post' twice"));
    }

    // Every length a crash could leave a log at, header and records alike: each is either read whole or
    // refused, and a log cut inside a record is never read as a log that ended.
    [Test]
    public void ReadingALogCutShortAtAnyLength_ReadsBackOnlyWhenTheCutFellAtTheEndOfARecord()
    {
        var whole = Logs.BytesOf(TwoCommands);
        var endOfTheHeader = Logs.HeaderBytesOf(whole);
        var lengthsOfAWholeLog = new[]
        {
            endOfTheHeader, endOfTheHeader + Logs.RecordBytes, endOfTheHeader + (2 * Logs.RecordBytes),
        };

        var readWhole = Logs.LengthsThatReadBack(whole);

        Assert.Multiple(() =>
        {
            Assert.That(readWhole, Is.EqualTo(lengthsOfAWholeLog));

            // The last of them is the whole log: nothing of it was left unread.
            Assert.That(whole, Has.Length.EqualTo(endOfTheHeader + (2 * Logs.RecordBytes)));
        });
    }

    [Test]
    public void TryReadNext_OfARecordNamingACommandTypeTheHeaderDoesNot_IsRefusedNamingTheKey()
    {
        var log = Logs.BytesOf(TwoCommands);
        Logs.SetFirstRecordsTypeKey(log, 404);

        var refusal = Assert.Throws<ByteFormatException>(() => Logs.CommandsIn(log));

        Assert.That(refusal.Message, Does.Contain("key 404"));
    }

    [Test]
    public void TryReadNext_OfARecordWhosePayloadIsLongerThanTheLogSaysACommandCarries_IsRefused()
    {
        var log = Logs.BytesOf(TwoCommands);
        Logs.SetPayloadByteLimit(log, 2);

        var refusal = Assert.Throws<ByteFormatException>(() => Logs.CommandsIn(log));

        Assert.That(refusal.Message, Does.Contain("payload").And.Contain("limit of 2"));
    }
}
