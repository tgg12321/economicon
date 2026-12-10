// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The field pass of <c>core-load</c>: the table store it writes row by row from parallel chunks, and the
/// ordered reduction that folds those rows into one number in chunk order, which is the number a chunk's
/// partial combined out of its place would change.
/// </summary>
public class CoreLoadFoldTests
{
    private const int Entities = 80;
    private const int ChurnPerTick = 40;

    // Five chunks of the field pass, the last one short: enough that a partial folded out of place is another
    // number, and more chunks than one thread of the sweep's eight would get.
    private const int FieldRows = 36;
    private const int ChunkSize = 8;
    private const ulong Seed = 7;

    private const int Column = 0;
    private const int Ticks = 3;

    private static readonly Fixed64 Half = Fixed64.FromRaw(Fixed64.One.Raw / 2);

    // Neither associative nor commutative: what the chunks before left grows by a sixty-fourth before this
    // chunk's partial is added, so every chunk weighs differently and any two partials folded the other way
    // round give another total.
    private static readonly Fixed64 Growth = Fixed64.One + Fixed64.FromRaw(Fixed64.One.Raw / 64);

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    public void Advance_SomeTicks_LeaveEveryFieldRowTheDrawsOfItsChunkGiveIt(int threads)
    {
        using var host = TheWorld(threads);

        Advance(host.World, Ticks);

        Assert.That(RawRows(host.World, CoreLoadModule.FieldId), Is.EqualTo(ExpectedField()));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    public void Advance_SomeTicks_LeaveTheFieldStoreFoldedInChunkOrder(int threads)
    {
        using var host = TheWorld(threads);

        Advance(host.World, Ticks);

        // Folded from the rows the run itself left, so this holds the order of the fold alone to account.
        Assert.That(
            RawRows(host.World, CoreLoadModule.TotalId),
            Is.EqualTo(new[] { FoldedInChunkOrder(RowsOf(host.World, CoreLoadModule.FieldId)) }));
    }

    private static CoreLoadWorld TheWorld(int threads) =>
        new(new CoreLoadModule(Entities, ChurnPerTick, FieldRows), threads, ChunkSize, seed: Seed);

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    private static Fixed64[] RowsOf(World world, NamespacedId store)
    {
        var rows = (TableStore)world.GetStore(store);
        return [.. rows.Read<Fixed64>(Column)];
    }

    private static long[] RawRows(World world, NamespacedId store)
    {
        var rows = RowsOf(world, store);
        var raw = new long[rows.Length];
        for (var row = 0; row < raw.Length; row++)
        {
            raw[row] = rows[row].Raw;
        }

        return raw;
    }

    // What the field store must hold after Ticks ticks, worked out from the public chunk streams alone: every
    // tick writes every row from the next draw of its own chunk's stream.
    private static long[] ExpectedField()
    {
        var rows = new Fixed64[FieldRows];
        for (var tick = 0; tick < Ticks; tick++)
        {
            for (var start = 0; start < rows.Length; start += ChunkSize)
            {
                var draws = RandomSource.ForChunk(
                    new WorldSeed(Seed), CoreLoadModule.FoldSystemId, start / ChunkSize, tick);
                var end = start + ChunkSize < rows.Length ? start + ChunkSize : rows.Length;
                for (var row = start; row < end; row++)
                {
                    rows[row] = (rows[row] * Half) + draws.NextFraction();
                }
            }
        }

        var raw = new long[rows.Length];
        for (var row = 0; row < raw.Length; row++)
        {
            raw[row] = rows[row].Raw;
        }

        return raw;
    }

    // The fold a single thread gives over the same chunks, first to last: each chunk's rows summed, the sums
    // combined in chunk order.
    private static long FoldedInChunkOrder(Fixed64[] rows)
    {
        var combined = Fixed64.Zero;
        for (var start = 0; start < rows.Length; start += ChunkSize)
        {
            var end = start + ChunkSize < rows.Length ? start + ChunkSize : rows.Length;
            var partial = Fixed64.Zero;
            for (var row = start; row < end; row++)
            {
                partial += rows[row];
            }

            combined = (combined * Growth) + partial;
        }

        return combined.Raw;
    }
}
