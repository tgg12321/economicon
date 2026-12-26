// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleScreenPack;

/// <summary>
/// What the sample screen's chart is drawn from: the highest and the lowest reading the lines hold on a tick,
/// as a table store of one row and two columns. A store and not a component, because a publication copies
/// store columns and a chart series follows one published value per tick rather than a value per entity.
/// </summary>
/// <remarks>
/// The two are picked out of the readings the lines already hold, with nothing but comparisons: no division
/// and no sum, so the pair is exact fixed point on every machine (.claude/rules/determinism.md, tier L).
/// </remarks>
internal sealed class SampleRange
{
    private readonly TableStore _range;

    /// <summary>Registers the store with the world being built, one per world this module is built into.</summary>
    internal SampleRange(ModuleBuilder builder) =>
        _range = builder.AddTableStore(
            SampleScreenModule.RangeId, rowCount: 1, typeof(Fixed64), typeof(Fixed64));

    /// <summary>
    /// Writes the readings the lines hold on this tick into the store, which is what the tick's publication
    /// then carries to the screen.
    /// </summary>
    internal void Record(ReadingRange readings)
    {
        _range.Write<Fixed64>(SampleScreenModule.RangeHighestColumn)[0] = readings.Highest;
        _range.Write<Fixed64>(SampleScreenModule.RangeLowestColumn)[0] = readings.Lowest;
    }
}
