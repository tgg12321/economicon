// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Render.Tests;

/// <summary>
/// <see cref="SpriteOrder"/> on its own: the order it puts a frame's items in, for the key shapes a frame
/// reaches. The renderer's own fixture proves the order through the pixels it draws; this one proves it over
/// key shapes a 200-sprite picture cannot reach, such as keys that differ in every byte of the key.
/// </summary>
public class DrawingOrderTests
{
    // A key as SpriteQueue.KeyOf builds it: the pass above the sort key, the sort key's sign bit flipped.
    private static ulong KeyOf(RenderPass pass, int sortKey) =>
        ((ulong)(uint)pass << 32) | ((uint)sortKey ^ 0x8000_0000u);

    private static int[] Ordered(ReadOnlySpan<ulong> keys, ReadOnlySpan<int> perPass)
    {
        var order = new SpriteOrder(keys.Length);
        order.Take(keys, perPass);
        return order.Drawn.ToArray();
    }

    [Test]
    public void Take_WithNoItems_DrawsNothing()
    {
        var perPass = new int[4];
        Assert.That(Ordered([], perPass), Is.Empty);
    }

    [Test]
    public void Take_WithOneItem_DrawsIt()
    {
        var perPass = new[] { 0, 1, 0, 0 };
        int[] expected = [0];
        Assert.That(Ordered([KeyOf(RenderPass.Scene, 3)], perPass), Is.EqualTo(expected));
    }

    [Test]
    public void Take_WithEveryKeyTheSame_LeavesThemInTheOrderTheyWereGiven()
    {
        var keys = new ulong[64];
        Array.Fill(keys, KeyOf(RenderPass.Ui, 0));
        var perPass = new[] { 0, 0, 0, keys.Length };
        Assert.That(Ordered(keys, perPass), Is.EqualTo(Enumerable.Range(0, keys.Length)));
    }

    [Test]
    public void Take_WithKeysOfOnePass_DrawsFromTheLowestSortKeyToTheHighest()
    {
        ulong[] keys =
        [
            KeyOf(RenderPass.Scene, 2),
            KeyOf(RenderPass.Scene, -5),
            KeyOf(RenderPass.Scene, 0),
            KeyOf(RenderPass.Scene, int.MaxValue),
            KeyOf(RenderPass.Scene, int.MinValue),
        ];

        var perPass = new[] { 0, keys.Length, 0, 0 };
        int[] expected = [4, 1, 2, 0, 3];
        Assert.That(Ordered(keys, perPass), Is.EqualTo(expected));
    }

    [Test]
    public void Take_WithItemsOfEveryPass_DrawsThePassesInTheOrderRenderPassDeclaresThem()
    {
        ulong[] keys =
        [
            KeyOf(RenderPass.Ui, 0),
            KeyOf(RenderPass.Scene, 0),
            KeyOf(RenderPass.Overlays, 0),
            KeyOf(RenderPass.Shadows, 0),
            KeyOf(RenderPass.Ui, -1),
        ];

        var perPass = new[] { 1, 1, 1, 2 };
        int[] expected = [3, 1, 2, 4, 0];
        Assert.That(Ordered(keys, perPass), Is.EqualTo(expected));
    }

    [Test]
    public void Take_WithKeysThatDifferInEveryByteOfTheSortKey_DrawsFromTheLowestKeyToTheHighest()
    {
        // One key per byte of the sort key, each the only one of its own value in that byte, so every
        // counting pass of the sort has to move something.
        int[] sortKeys = [0x0100_0000, 0x0001_0000, 0x0000_0100, 0x0000_0001, 0x0101_0101, 0];
        var keys = Array.ConvertAll(sortKeys, key => KeyOf(RenderPass.Scene, key));

        var perPass = new[] { 0, keys.Length, 0, 0 };
        int[] expected = [5, 3, 2, 1, 0, 4];
        Assert.That(Ordered(keys, perPass), Is.EqualTo(expected));
    }

    [Test]
    public void Take_WithEqualKeysAcrossEveryMovingPass_KeepsTheOrderTheyWereGiven()
    {
        // Pairs of equal keys whose bytes differ from the next pair's in every byte: a pass that is not
        // stable would swap the members of a pair.
        ulong[] keys =
        [
            KeyOf(RenderPass.Scene, 0x0201_0201), KeyOf(RenderPass.Scene, 0x0201_0201),
            KeyOf(RenderPass.Scene, 0x0102_0102), KeyOf(RenderPass.Scene, 0x0102_0102),
            KeyOf(RenderPass.Ui, 0x0102_0102), KeyOf(RenderPass.Ui, 0x0102_0102),
        ];

        var perPass = new[] { 0, 4, 0, 2 };
        int[] expected = [2, 3, 0, 1, 4, 5];
        Assert.That(Ordered(keys, perPass), Is.EqualTo(expected));
    }

    [Test]
    public void Take_WithMoreDistinctKeysThanOneCountingPassHasDigits_DrawsThemFromTheLowestToTheHighest()
    {
        // 1,000 distinct sort keys, which no single byte of a key can tell apart.
        const int items = 1_000;
        var keys = new ulong[items];
        for (var item = 0; item < items; item++)
        {
            keys[item] = KeyOf(RenderPass.Scene, items - item);
        }

        var drawn = Ordered(keys, new[] { 0, items, 0, 0 });
        Assert.That(drawn, Is.EqualTo(Enumerable.Range(0, items).Reverse()));
    }

    [Test]
    public void Of_AfterTaking_SaysWhereEachPassesRunBeginsAndEnds()
    {
        ulong[] keys =
        [
            KeyOf(RenderPass.Scene, 0),
            KeyOf(RenderPass.Ui, 0),
            KeyOf(RenderPass.Ui, 0),
        ];

        var order = new SpriteOrder(keys.Length);
        order.Take(keys, new[] { 0, 1, 0, 2 });

        Assert.Multiple(() =>
        {
            Assert.That(order.Of(RenderPass.Shadows), Is.EqualTo((0, 0)));
            Assert.That(order.Of(RenderPass.Scene), Is.EqualTo((0, 1)));
            Assert.That(order.Of(RenderPass.Overlays), Is.EqualTo((1, 1)));
            Assert.That(order.Of(RenderPass.Ui), Is.EqualTo((1, 3)));
        });
    }

    [Test]
    public void Take_FrameAfterFrame_AllocatesNothing()
    {
        var keys = new ulong[4_096];
        for (var item = 0; item < keys.Length; item++)
        {
            keys[item] = KeyOf(item % 2 == 0 ? RenderPass.Scene : RenderPass.Ui, item % 37);
        }

        var perPass = new[] { 0, keys.Length / 2, 0, keys.Length / 2 };
        var order = new SpriteOrder(keys.Length);
        order.Take(keys, perPass);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 16; frame++)
        {
            order.Take(keys, perPass);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
