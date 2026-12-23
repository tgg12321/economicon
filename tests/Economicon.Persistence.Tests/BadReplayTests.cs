// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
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

    /// <summary>
    /// A world input no world can have is refused by the reader, naming the input and the value, rather than
    /// read back for a playback to hand a constructor that rejects it: the world builder answers such a
    /// number with a load error and the ID allocator with a bad argument, and a reader of untrusted bytes
    /// raises neither (adversary round 1, finding 2). The floors are the builder's own
    /// (<c>Economicon.Sim.WorldBuilder.Build</c>).
    /// </summary>
    [TestCase(WorldInput.ChunkSize, 0, "chunk size")]
    [TestCase(WorldInput.MaximumLiveEntityIds, 0, "maximum live entity IDs")]
    [TestCase(WorldInput.StartingEntityRows, -1, "starting entity rows")]
    [TestCase(WorldInput.StartingEntityCommands, -1, "starting entity commands")]
    [TestCase(WorldInput.CheckpointInterval, 0, "checkpoint interval")]
    [TestCase(WorldInput.CommandCapacity, -1, "command capacity")]
    [TestCase(WorldInput.CommandPayloadByteCapacity, -1, "command payload byte capacity")]
    [TestCase(WorldInput.CommandPayloadByteLimit, -1, "command payload byte limit")]
    [TestCase(WorldInput.EventCapacity, -1, "event capacity")]
    public void ReadFrom_OfAReplayWhoseWorldInputNoWorldCanHave_IsRefusedNamingTheInputAndTheValue(
        WorldInput which, int value, string named)
    {
        byte[] bytes = [.. Replays.Shapes[4]];
        Replays.SetWorldInput(bytes, which, value);

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo(named));
            Assert.That(refusal.Offset, Is.EqualTo(Replays.WorldInputAt(bytes, which)));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"found {value}")));
        });
    }

    // A flipped byte high in a world input makes a number no machine could hold a world of. The default
    // limits refuse it, so a playback never tries to make room for it.
    [Test]
    public void ReadFrom_OfAReplayWhoseWorldInputIsLargerThanAnyWorld_IsRefusedNamingTheInput()
    {
        byte[] bytes = [.. Replays.Shapes[4]];
        Replays.SetWorldInput(bytes, WorldInput.CommandCapacity, int.MaxValue);

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.That(refusal.What, Is.EqualTo("command capacity"));
    }

    /// <summary>
    /// The pack list and the content hash are bytes a replay carries like any other, so a count larger than
    /// the caller accepts is refused where it is read rather than turned into an array
    /// (<see cref="Replays.PackedShape"/> is the one shape recorded over packs).
    /// </summary>
    [Test]
    public void ReadFrom_OfAReplayNamingMorePacksThanTheCallersLimit_IsRefusedNamingTheLimitAndThePacks()
    {
        var bytes = Replays.PackedShape;
        const int Limit = 1;

        var refusal = Assert.Throws<ByteFormatException>(
            () => Replays.ReadFrom(bytes, new ReplayReadLimits { MaxPacks = Limit }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("packs"));
            Assert.That(refusal.Offset, Is.EqualTo(Replays.PackCountAt(bytes)));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"over the limit of {Limit}")));
        });
    }

    /// <summary>
    /// The code part is bytes a replay carries like any other, so a count of assemblies larger than the
    /// caller accepts is refused where it is read rather than turned into an array
    /// (<see cref="Replays.CodedShape"/> is the one shape recorded over packs that brought code).
    /// </summary>
    [Test]
    public void ReadFrom_OfAReplayNamingMoreCodeFilesThanTheCallersLimit_IsRefusedNamingTheLimitAndTheCode()
    {
        var bytes = Replays.CodedShape;
        const int Limit = 1;

        var refusal = Assert.Throws<ByteFormatException>(
            () => Replays.ReadFrom(bytes, new ReplayReadLimits { MaxCodeFiles = Limit }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("pack code"));
            Assert.That(refusal.Offset, Is.EqualTo(Replays.CodeCountAt(bytes)));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"over the limit of {Limit}")));
        });
    }

    // A count no file that size could hold is refused against the bytes left, not against the limit, so a
    // damaged number within the limit never makes room for packs the replay does not carry.
    [Test]
    public void ReadFrom_OfAReplayNamingMorePacksThanItsBytesCanHold_IsRefusedNamingThePacks()
    {
        byte[] bytes = [.. Replays.PackedShape];
        var countAt = Replays.PackCountAt(bytes);
        Replays.SetPackCount(bytes, (uint)new ReplayReadLimits().MaxPacks);

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("packs"));
            Assert.That(refusal.Offset, Is.EqualTo(countAt));
            Assert.That(refusal.Message, Does.Contain("left"));
        });
    }

    // Cut with the last pack's last number gone: enough bytes left for the count to stand, too few for the
    // packs it names.
    [Test]
    public void ReadFrom_OfAReplayCutShortInsideItsPackList_IsRefusedNamingWhereItStops()
    {
        var whole = Replays.PackedShape;
        var cutShort = whole[..(Replays.ContentHashAt(whole) - sizeof(int))];

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(cutShort))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("pack version"));
            Assert.That(refusal.Offset, Is.InRange(Replays.FirstPackIdAt(whole), cutShort.Length));
            Assert.That(refusal.Message, Does.Contain("left"));
        });
    }

    // A load refuses two packs of one name, so a replay head naming one twice was not written by a load:
    // it is refused here, where the file is read, rather than reaching the fingerprint comparison.
    [Test]
    public void ReadFrom_OfAReplayNamingOnePackTwice_IsRefusedAtTheSecondCopyOfTheName()
    {
        var pack = Replays.PacksRecorded[0];
        var twice = ContentFingerprint.Of([pack, pack], [], [], Replays.ContentHashRecorded);
        var bytes = Replays.BytesOf(commands: 1, checkpoints: 1, twice);

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("pack"));
            // The second copy is the last pack, so it begins one pack's bytes before the content hash.
            Assert.That(
                refusal.Offset,
                Is.EqualTo(Replays.ContentHashAt(bytes) - sizeof(uint) - pack.Id.Length - (3 * sizeof(int))));
            Assert.That(refusal.Message, Does.Contain(pack.Id).And.Contain("twice"));
        });
    }

    // A pack is named by the part of an ID that stands before the colon, so a colon in it is not one.
    [Test]
    public void ReadFrom_OfAReplayWhosePackIsNotNamedLikeAPack_IsRefusedNamingThePackAndWhyItIsNot()
    {
        byte[] bytes = [.. Replays.PackedShape];
        var idAt = Replays.FirstPackIdAt(bytes);
        bytes[idAt + sizeof(uint)] = (byte)':';

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("pack"));
            Assert.That(refusal.Offset, Is.EqualTo(idAt));
            Assert.That(refusal.Message, Does.Contain("is not a pack ID"));
        });
    }

    [Test]
    public void ReadFrom_OfAReplayWhosePackVersionIsLargerThanAVersionCanBe_IsRefusedNamingThePart()
    {
        byte[] bytes = [.. Replays.PackedShape];
        var versionAt = Replays.FirstPackVersionAt(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(versionAt), PackVersion.MaxPart + 1);

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("pack version major"));
            Assert.That(refusal.Offset, Is.EqualTo(versionAt));
            Assert.That(
                refusal.Message,
                Does.Contain(
                    string.Create(
                        CultureInfo.InvariantCulture, $"a version part is from 0 to {PackVersion.MaxPart}")));
        });
    }

    // The same replay read whole: the refusals above are the damage's doing, not the pack list's.
    [Test]
    public void ReadFrom_OfAReplayRecordedOverPacks_ReadsThePacksAndTheContentHash()
    {
        var replay = Replays.ReadFrom(Replays.PackedShape);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Content.Packs, Is.EqualTo(Replays.PacksRecorded));
            Assert.That(replay.Content.ContentHash, Is.EqualTo(Replays.ContentHashRecorded));
        });
    }

    [Test]
    public void ReadFrom_OfAReplayWhoseWorldInputIsOverTheCallersLimit_IsRefusedNamingTheLimit()
    {
        var limit = Replays.Inputs.ChunkSize - 1;

        var refusal = Assert.Throws<ByteFormatException>(
            () => Replays.ReadFrom(Replays.Shapes[4], new ReplayReadLimits { MaxWorldInput = limit }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("chunk size"));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"to {limit}")));
        });
    }
}
