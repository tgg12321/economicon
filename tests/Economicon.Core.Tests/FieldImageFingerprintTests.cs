// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The same-pixels check: a fixed set of grids, both element types and every edge the mapping has, each
/// rendered and its pixels folded into one 64-bit fingerprint, and the whole set folded into one more. Every
/// fingerprint is compared with a constant recorded here. CI runs this on Windows x64, Linux x64 and macOS
/// ARM64, so a colour that came out one step different on one machine turns that grid's row red on that
/// machine alone.
/// </summary>
public class FieldImageFingerprintTests
{
    // FNV-1a's 64-bit offset basis and prime, as Fixed64FingerprintTests folds with.
    private const ulong OffsetBasis = 14695981039346656037UL;

    private const ulong Prime = 1099511628211UL;

    // The whole set folded in the order Set declares, each grid's own fingerprint one word of it. This is the
    // one number the goal asks CI to agree on across the three runners; the rows below say which grid moved.
    private const ulong WholeSetFingerprint = 0xFF73_933A_B838_277C;

    // The set, in a fixed order. Every grid is small enough to render in microseconds, and between them they
    // carry both element types, every edge of the mapping, a row length that is a multiple of neither 4 nor 8,
    // a single row, a single column, a single cell, and two smooth fields a person can look at.
    private static readonly Grid[] Set =
    [
        new("a single cell", 1, 1, FieldElementType.Whole, [0], 0x0217_66B2_215B_E18E),
        new("the orientation grid", 3, 2, FieldElementType.Whole, FieldGrids.Orientation, 0x5BDB_B8B7_CC4E_152D),
        new("a cell on every stop", 3, 3, FieldElementType.Whole, FieldGrids.EveryStop, 0xEECA_5D95_D668_0C1C),
        new("every value equal", 4, 4, FieldElementType.Whole, FieldGrids.Flat(4, 4, 7), 0xC22A_CAB0_A44F_A97D),
        new("the whole whole-number range", 3, 3, FieldElementType.Whole, FieldGrids.WholeRange, 0x6D76_8ECF_5D88_B25F),
        new("negative values in a fifteen-byte row", 5, 3, FieldElementType.Whole, FieldGrids.Run(-100, 15), 0xBE02_B985_A6FB_821D),
        new("one row", 7, 1, FieldElementType.Whole, FieldGrids.Spread(7, 1, 1_000), 0x228A_3D19_C9FF_D974),
        new("one column", 1, 7, FieldElementType.Whole, FieldGrids.Spread(1, 7, 2_000), 0xD6BE_4C93_5F1E_6910),
        new("a sweep over every magnitude", 256, 64, FieldElementType.Whole, FieldGrids.Spread(256, 64, 3_000), 0x6DFE_CA77_D0E1_2F43),
        new("a bowl", 97, 61, FieldElementType.Whole, FieldGrids.Bowl(97, 61), 0xEFAC_6743_6134_31D6),
        new("the Fixed64 orientation grid", 3, 2, FieldElementType.Fixed64, FieldGrids.Orientation, 0xA280_1170_9218_EA32),
        new(
            "the whole Fixed64 range",
            2,
            2,
            FieldElementType.Fixed64,
            [Fixed64.MinValue.Raw, -1, 0, Fixed64.MaxValue.Raw],
            0x8019_AE9E_8B56_E5D1),
        new("a Fixed64 diagonal", 64, 48, FieldElementType.Fixed64, FieldGrids.Diagonal(64, 48), 0x2448_9C8C_FE65_7765),
        new("Fixed64 values around one", 8, 6, FieldElementType.Fixed64, FieldGrids.AroundOne(8, 6, 40_000), 0x6E13_3DDF_D020_931E),
    ];

    private static IEnumerable<TestCaseData> Grids() =>
        Set.Select(grid => new TestCaseData(grid).SetArgDisplayNames(grid.Name));

    [TestCaseSource(nameof(Grids))]
    public void Grid_Rendered_FoldsToItsRecordedFingerprint(Grid grid)
    {
        var fingerprint = FingerprintOf(grid);

        Assert.That(
            fingerprint,
            Is.EqualTo(grid.Fingerprint),
            FormattableString.Invariant($"The grid '{grid.Name}' folded to 0x{fingerprint:X16}"));
    }

    [Test]
    public void TheWholeSet_Rendered_FoldsToItsRecordedFingerprint()
    {
        var fingerprint = OffsetBasis;
        foreach (var grid in Set)
        {
            fingerprint = Fold(fingerprint, FingerprintOf(grid));
        }

        Assert.That(
            fingerprint,
            Is.EqualTo(WholeSetFingerprint),
            FormattableString.Invariant($"The whole set folded to 0x{fingerprint:X16}"));
    }

    // Without this the rows above could all pass over a set that had quietly collapsed - every grid one cell
    // of one colour, say - and say nothing about any machine. It checks the set is the one the goal asks for.
    [Test]
    public void TheSet_IsTheSpreadTheFingerprintsAreTakenOver()
    {
        var colours = Set.SelectMany(PixelsOf).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                Set.Select(grid => grid.ElementType).Distinct().Order(),
                Is.EqualTo(new[] { FieldElementType.Whole, FieldElementType.Fixed64 }),
                "both element types drawn");
            Assert.That(
                FieldRamp.Stops.ToArray().Where(stop => !colours.Contains(stop)),
                Is.Empty,
                "stops no cell in the set lands on");
            // Measured over this set: 488 of the ramp's 2,041 colours appear. The floor is far under that
            // and far over an accident, as Fixed64FingerprintTests' spread floors are: a set that had lost
            // its two smooth fields, or whose generated grids had collapsed, would fall through it.
            Assert.That(colours.Distinct().Count(), Is.GreaterThan(250), "distinct colours in the set");
            Assert.That(
                Set.Count(NoSpread),
                Is.EqualTo(2),
                "grids with no spread at all: the single cell and the all-equal grid");
        });
    }

    private static FieldColour[] PixelsOf(Grid grid)
    {
        var pixels = Render(grid).Pixels.ToArray();
        var colours = new FieldColour[pixels.Length / 3];
        for (var index = 0; index < colours.Length; index++)
        {
            colours[index] = new FieldColour(pixels[index * 3], pixels[(index * 3) + 1], pixels[(index * 3) + 2]);
        }

        return colours;
    }

    // A grid drawn over a range of no width at all: the ramp's first stop everywhere, and the one case the
    // mapping cannot divide by.
    private static bool NoSpread(Grid grid)
    {
        var description = Render(grid).Description;

        return description.Minimum == description.Maximum;
    }

    private static FieldImage Render(Grid grid)
    {
        var rasterizer = new FieldRasterizer();

        return grid.ElementType == FieldElementType.Fixed64
            ? rasterizer.Render(grid.Width, grid.Height, Array.ConvertAll(grid.Raws, Fixed64.FromRaw))
            : rasterizer.Render(grid.Width, grid.Height, grid.Raws);
    }

    /// <summary>
    /// One grid's fingerprint: its size, its element type and the two ends of the range it was drawn over,
    /// then every pixel byte. The description is folded in as well because the same pixels under a different
    /// stated range mean a different picture to whoever reads it.
    /// </summary>
    private static ulong FingerprintOf(Grid grid)
    {
        var image = Render(grid);
        var description = image.Description;

        var fingerprint = Fold(OffsetBasis, (ulong)description.Width);
        fingerprint = Fold(fingerprint, (ulong)description.Height);
        fingerprint = Fold(fingerprint, (ulong)description.ElementType);
        fingerprint = Fold(fingerprint, (ulong)description.Minimum);
        fingerprint = Fold(fingerprint, (ulong)description.Maximum);
        foreach (var value in image.Pixels)
        {
            fingerprint = Fold(fingerprint, value);
        }

        return fingerprint;
    }

    // FNV-1a's step, taken a word at a time. An xor and a multiply by an odd number are both reversible, so
    // two runs that differ in one word can never fold to the same fingerprint, however many words follow.
    private static ulong Fold(ulong fingerprint, ulong word) => (fingerprint ^ word) * Prime;

    /// <summary>One grid of the set: how to draw it, and the fingerprint its pixels must fold to.</summary>
    public sealed class Grid
    {
        internal Grid(
            string name, int width, int height, FieldElementType elementType, long[] raws, ulong fingerprint)
        {
            Name = name;
            Width = width;
            Height = height;
            ElementType = elementType;
            Raws = raws;
            Fingerprint = fingerprint;
        }

        internal string Name { get; }

        internal int Width { get; }

        internal int Height { get; }

        internal FieldElementType ElementType { get; }

        /// <summary>The cells row by row from the top: whole numbers, or a Fixed64's raw count of steps.</summary>
        internal long[] Raws { get; }

        internal ulong Fingerprint { get; }

        public override string ToString() => Name;
    }
}
