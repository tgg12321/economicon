// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

// What state points at content by. Its dense ID comes from a load, its bytes come from a save or a peer, so
// both the call that makes one and the eight bytes a reader hands it have to give a reference that means
// something.
public class ContentRefTests
{
    private const int Limit = 64;

    [Test]
    public void Of_ADenseId_PointsAtThatContent()
    {
        var reference = ContentRef.Of(42);

        Assert.Multiple(() =>
        {
            Assert.That(reference.DenseId, Is.EqualTo(42));
            Assert.That(reference.HasContent, Is.True);
        });
    }

    [Test]
    public void Of_TheFirstDenseId_PointsAtIt()
    {
        var reference = ContentRef.Of(0);

        Assert.Multiple(() =>
        {
            Assert.That(reference.DenseId, Is.Zero);
            Assert.That(reference.HasContent, Is.True);
            Assert.That(reference, Is.Not.EqualTo(ContentRef.None));
        });
    }

    [Test]
    public void Of_TheLastDenseId_PointsAtIt()
    {
        var reference = ContentRef.Of(int.MaxValue);

        Assert.Multiple(() =>
        {
            Assert.That(reference.DenseId, Is.EqualTo(int.MaxValue));
            Assert.That(reference.HasContent, Is.True);
        });
    }

    [Test]
    public void Of_ANegativeDenseId_IsRefused() =>
        Assert.That(() => ContentRef.Of(-1), Throws.TypeOf<ArgumentOutOfRangeException>());

    // The zero bytes a new table column or a new component starts out as: no content, not the first def.
    [Test]
    public void None_IsTheValueOfZeroBytes()
    {
        Assert.Multiple(() =>
        {
            Assert.That(default(ContentRef), Is.EqualTo(ContentRef.None));
            Assert.That(ContentRef.None.HasContent, Is.False);
            Assert.That(ContentRef.None.DenseId, Is.EqualTo(ContentRef.NoContent));
        });
    }

    [Test]
    public void Equals_TwoReferencesToTheSameContent_IsTrue()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ContentRef.Of(7) == ContentRef.Of(7), Is.True);
            Assert.That(ContentRef.Of(7) != ContentRef.Of(8), Is.True);
        });
    }

    [TestCase(0, "no content")]
    [TestCase(42, "content 42")]
    public void ToString_OfAReference_SaysWhatItPointsAt(int denseId, string expected) =>
        Assert.That(
            (denseId == 0 ? ContentRef.None : ContentRef.Of(denseId)).ToString(),
            Is.EqualTo(expected));

    // The build's own writer and reader, which is how a reference travels in a command payload or a record.
    [Test]
    public void Read_OfTheBytesWriteGave_IsTheSameReference()
    {
        var writer = new ByteWriter(Limit);
        ContentRef.Write(writer, ContentRef.Of(1234));

        var reader = new ByteReader(writer.Written);
        var read = ContentRef.Read(ref reader);
        var left = reader.Remaining;

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.EqualTo(ContentRef.Of(1234)));
            Assert.That(left, Is.Zero);
        });
    }

    // Eight bytes from a save or a peer are whatever they are. Every one of them is a reference: the ones
    // that are no dense ID point at no content, so nothing reads a def slot out of them.
    [TestCase((byte)0xFF)]
    [TestCase((byte)0x80)]
    public void Read_OfBytesThatAreNoDenseId_PointsAtNoContent(byte fill)
    {
        var bytes = new byte[sizeof(long)];
        Array.Fill(bytes, fill);

        var reader = new ByteReader(bytes);
        var read = ContentRef.Read(ref reader);

        Assert.Multiple(() =>
        {
            Assert.That(read.HasContent, Is.False);
            Assert.That(read.DenseId, Is.EqualTo(ContentRef.NoContent));
        });
    }
}
