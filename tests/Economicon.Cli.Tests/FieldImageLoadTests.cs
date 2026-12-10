// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>field-image</c> scenario's tick: one picture of a grid of whole numbers, written to a file the
/// load opens once and rewinds before every tick. The format itself is pinned by the encoder's own tests
/// (Economicon.Core.Tests); what is checked here is that a tick really writes one whole picture of the
/// grid's size, that the file holds one and not a pile of them, and that the grid spans the whole ramp.
/// </summary>
public class FieldImageLoadTests
{
    // Small enough that a Debug build draws it well inside the fast tier's second, and not square, so a
    // width and a height swapped anywhere would show in the header below.
    private const int Width = 48;
    private const int Height = 32;

    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // The load holds the file open for writing while a pass runs, so a reader has to allow that; File's own
    // helpers do not.
    private static byte[] PictureIn(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var copy = new MemoryStream();
        file.CopyTo(copy);
        return copy.ToArray();
    }

    [Test]
    public void RunTick_OneTick_WritesOnePictureOfTheGridsSize()
    {
        using var load = new FieldImageLoad(Width, Height);

        load.RunTick();

        var file = PictureIn(load.FilePath);
        Assert.That(file.AsSpan(0, Signature.Length).SequenceEqual(Signature), Is.True);
        Assert.That(BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(16)), Is.EqualTo((uint)Width));
        Assert.That(BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(20)), Is.EqualTo((uint)Height));
        Assert.That(load.BytesWritten, Is.EqualTo(file.Length));
    }

    // The file is rewound and not appended to: a pass of a hundred ticks must leave one picture on disk and
    // not a hundred, or the scenario would measure the disk filling up rather than the work.
    [Test]
    public void RunTick_ASecondTick_LeavesOneWholePictureInTheFile()
    {
        using var load = new FieldImageLoad(Width, Height);

        load.RunTick();
        var afterOne = PictureIn(load.FilePath);
        load.RunTick();
        var afterTwo = PictureIn(load.FilePath);

        Assert.That(afterTwo, Is.EqualTo(afterOne));

        // Both ticks wrote a whole picture, so the running count is twice one picture while the file holds one.
        Assert.That(load.BytesWritten, Is.EqualTo(2L * afterOne.Length));
    }

    // The scenario's grid is the one the budget was measured on: the whole of what a long holds, so every
    // stop of the ramp is reached and the picture's compression is what a real field's would be.
    [Test]
    public void Values_TheGrid_SpanTheWholeRangeOfAWholeNumber()
    {
        using var load = new FieldImageLoad(Width, Height);

        var values = load.Values;

        Assert.That(values.Length, Is.EqualTo(Width * Height));
        Assert.That(values[0], Is.EqualTo(long.MinValue));
        Assert.That(values[^1], Is.EqualTo(long.MaxValue));
        Assert.That(values.ToArray(), Is.Ordered.Ascending);
    }

    [Test]
    public void Constructor_TheScenariosOwnSize_IsTheGridTheBudgetWasMeasuredOn()
    {
        using var load = new FieldImageLoad();

        Assert.That(FieldImageLoad.SideCells, Is.EqualTo(2_048));
        Assert.That(load.Values.Length, Is.EqualTo(2_048 * 2_048));
    }

    [TestCase(0, 1)]
    [TestCase(-1, 1)]
    [TestCase(1, 0)]
    [TestCase(1, -1)]
    public void Constructor_AGridWithNoCells_ThrowsNamingTheDimension(int width, int height)
    {
        Assert.That(() => new FieldImageLoad(width, height), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    // The file is the load's own scratch and nothing is meant to outlive the pass that made it.
    [Test]
    public void Dispose_AfterAPass_LeavesNoFileBehind()
    {
        var load = new FieldImageLoad(Width, Height);
        var path = load.FilePath;
        load.RunTick();

        load.Dispose();

        Assert.That(File.Exists(path), Is.False);
    }
}
