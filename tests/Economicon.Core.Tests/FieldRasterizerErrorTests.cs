// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class FieldRasterizerErrorTests
{
    [TestCase(0, 2, "at least one cell wide", TestName = "Render_AZeroWidth_SaysAGridIsAtLeastOneCellWide")]
    [TestCase(-1, 2, "at least one cell wide", TestName = "Render_ANegativeWidth_SaysAGridIsAtLeastOneCellWide")]
    [TestCase(2, 0, "at least one cell tall", TestName = "Render_AZeroHeight_SaysAGridIsAtLeastOneCellTall")]
    [TestCase(2, -1, "at least one cell tall", TestName = "Render_ANegativeHeight_SaysAGridIsAtLeastOneCellTall")]
    public void Render_ADimensionBelowOne_ThrowsNamingTheReason(int width, int height, string reason) =>
        Assert.That(
            () => new FieldRasterizer().Render(width, height, Array.Empty<long>()),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(reason));

    [TestCase(0, 2, "at least one cell wide", TestName = "Render_AFixed64GridOfZeroWidth_SaysAGridIsAtLeastOneCellWide")]
    [TestCase(2, 0, "at least one cell tall", TestName = "Render_AFixed64GridOfZeroHeight_SaysAGridIsAtLeastOneCellTall")]
    public void Render_AFixed64GridWithADimensionBelowOne_ThrowsNamingTheReason(int width, int height, string reason) =>
        Assert.That(
            () => new FieldRasterizer().Render(width, height, Array.Empty<Fixed64>()),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(reason));

    [TestCase(5, TestName = "Render_OneValueShort_ThrowsNamingBothCounts")]
    [TestCase(7, TestName = "Render_OneValueTooMany_ThrowsNamingBothCounts")]
    [TestCase(0, TestName = "Render_NoValuesAtAll_ThrowsNamingBothCounts")]
    public void Render_ValuesOfTheWrongLength_ThrowsNamingBothCounts(int given) =>
        Assert.That(
            () => new FieldRasterizer().Render(width: 3, height: 2, new long[given]),
            Throws.ArgumentException.With.Message.Contains($"needs 6 values, one for each cell; {given} were given"));

    [Test]
    public void Render_AFixed64GridOfTheWrongLength_ThrowsNamingBothCounts() =>
        Assert.That(
            () => new FieldRasterizer().Render(width: 3, height: 2, new Fixed64[5]),
            Throws.ArgumentException.With.Message.Contains("needs 6 values, one for each cell; 5 were given"));

    [Test]
    public void Render_MoreCellsThanTheEncoderCanWrite_ThrowsNamingTheCountAndTheLimit() =>
        // The pixel limit is the encoder's, since every field image is written through it.
        Assert.That(
            () => new FieldRasterizer().Render(width: 4097, height: 4096, Array.Empty<long>()),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains("holds 16781312 cells; a field image holds at most 16777216"));
}
