// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A replay comes off a disk, out of a bug report or from another player, so it is untrusted input (design
/// section 8): one that is too large, that names more than a reader accepts, that stops in the middle, whose
/// sections say the wrong thing, or that carries bytes past its last section is refused, and the refusal says
/// where in the file the trouble is.
/// </summary>
/// <remarks>
/// Every limit is the caller's, not this build's: each test here hands <see cref="Replay.ReadFrom"/> its own
/// numbers and sees the same replay accepted under one set and refused under another.
/// </remarks>
public class BadReplayTests
{
    [Test]
    public void ReadFrom_OfAReplayLargerThanTheCallersLimit_IsRefusedNamingTheLimitAndTheFile()
    {
        var bytes = Replays.Shapes[0];
        var limit = bytes.Length - 1;

        var refusal = Assert.Throws<ByteFormatException>(
            () => Replays.ReadFrom(bytes, new ReplayReadLimits { MaxReplayBytes = limit }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("the replay"));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"limit of {limit} bytes")));
        });
    }

    // The same replay under a limit it fits: the refusal above is the limit's doing, not the file's.
    [Test]
    public void ReadFrom_OfAReplayWithinTheCallersLimit_ReadsIt()
    {
        var bytes = Replays.Shapes[4];

        var replay = Replays.ReadFrom(bytes, new ReplayReadLimits { MaxReplayBytes = bytes.Length });

        Assert.That(replay.Checkpoints, Has.Count.EqualTo(2));
    }

    [Test]
    public void ReadFrom_OfAReplayNamingMoreModulesThanTheCallersLimit_IsRefusedNamingTheLimitAndTheModules()
    {
        var limit = Replays.ModuleCount - 1;

        var refusal = Assert.Throws<ByteFormatException>(
            () => Replays.ReadFrom(Replays.Shapes[0], new ReplayReadLimits { MaxModules = limit }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("modules"));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"over the limit of {limit}")));
        });
    }

    [Test]
    public void ReadFrom_OfAReplayWithASectionLargerThanTheCallersLimit_IsRefusedNamingTheLimitAndTheSection()
    {
        const int Limit = 4;

        var refusal = Assert.Throws<ByteFormatException>(
            () => Replays.ReadFrom(Replays.Shapes[2], new ReplayReadLimits { MaxChunkBytes = Limit }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("chunk"));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"over the limit of {Limit}")));
        });
    }

    [Test]
    public void ReadFrom_OfAReplayCutShort_IsRefusedNamingWhereItStops()
    {
        var whole = Replays.Shapes[4];
        var cutShort = whole[..^4];

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(cutShort))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("chunk"));
            Assert.That(refusal.Offset, Is.InRange(Replays.FirstChunkLengthAt(whole), cutShort.Length));
            Assert.That(refusal.Message, Does.Contain("left"));
        });
    }

    [Test]
    public void ReadFrom_OfAReplayWhoseSectionSaysItIsLongerThanItIs_IsRefusedNamingThatSection()
    {
        byte[] bytes = [.. Replays.Shapes[4]];
        var lengthAt = Replays.FirstChunkLengthAt(bytes);
        Replays.SetFirstChunkLength(bytes, (uint)bytes.Length);

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("chunk"));
            Assert.That(refusal.Offset, Is.EqualTo(lengthAt));
            Assert.That(refusal.Message, Does.Contain("after its length"));
        });
    }

    // Chunks run to the end of the file, so bytes after the last one are bytes that cannot open a chunk of
    // their own: too few to say what kind they are and how long. A whole chunk of an unknown kind is not
    // this - a reader steps over that by design (see ReplayTests).
    [Test]
    public void ReadFrom_OfAReplayWithBytesAfterItsLastSection_IsRefusedNamingWhereTheyStart()
    {
        var whole = Replays.Shapes[4];
        byte[] withStrayBytes = [.. whole, 9, 9, 9];

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(withStrayBytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("chunk"));
            Assert.That(refusal.Offset, Is.EqualTo(whole.Length + sizeof(byte)));
        });
    }
}
