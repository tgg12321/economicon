// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

// A picture the decoder is handed came out of a pack somebody shared, so a file damaged in transit, cut short
// by a failed copy or written by something that is not a PNG encoder must be turned away with the one
// exception a loader catches, and the message must say which file it was and what is wrong with it: nobody
// can step through a picture a modder posted.
[TestFixture]
internal sealed class PngDecoderRefusalTests
{
    private const string Source = "packs/mod/art/tile.png";

    /// <summary>The eight signature bytes and the whole IHDR chunk: four length, four type, 13 data, four CRC.</summary>
    private const int SignatureAndHeader = 8 + 4 + 4 + 13 + 4;

    /// <summary>A chunk's own header: four bytes of length and four of type.</summary>
    private const int ChunkHeader = 8;

    [TestCaseSource(nameof(MalformedFiles))]
    public void Read_AMalformedFile_IsRefusedSayingWhatIsWrong(byte[] file, string says)
    {
        var decoder = new PngDecoder();

        var refusal = Assert.Throws<PngFormatException>(() => decoder.Read(file, Source));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.StartWith(Source + " is not a PNG this engine reads:"));
            Assert.That(refusal.Message, Does.Contain(says));
        });
    }

    private static IEnumerable<TestCaseData> MalformedFiles()
    {
        yield return Case(
            "a bad signature",
            WithByteChanged(Whole().Build(), 1, 0x00),
            "it does not start with the eight bytes every PNG starts with");

        yield return Case(
            "a CRC mismatch",
            (Whole() with { WrongCrcOn = "IHDR" }).Build(),
            "chunk IHDR carries CRC 0x");

        yield return Case(
            "IHDR missing",
            (Whole() with { WithIhdr = false }).Build(),
            "its first chunk is IDAT; the specification says IHDR is first");

        yield return Case(
            "IHDR not first",
            (Whole() with { BeforeIhdr = [("gAMA", [0, 1, 134, 160])] }).Build(),
            "its first chunk is gAMA; the specification says IHDR is first");

        yield return Case(
            "no chunks at all",
            (Whole() with { WithIhdr = false, WithIdat = false, WithIend = false }).Build(),
            "it holds no chunks at all, so it holds no header and no pixels");

        yield return Case(
            "zero width",
            (Whole() with { DeclaredWidth = 0 }).Build(),
            "its header says the image is 0 by 3 pixels, and an image is at least one by one");

        yield return Case(
            "zero height",
            (Whole() with { DeclaredHeight = 0 }).Build(),
            "its header says the image is 4 by 0 pixels, and an image is at least one by one");

        yield return Case(
            "an unknown compression method",
            (Whole() with { Compression = 1 }).Build(),
            "its header names compression method 1; PNG defines only 0, which is deflate");

        yield return Case(
            "an unknown filter method",
            (Whole() with { FilterMethod = 2 }).Build(),
            "its header names filter method 2; PNG defines only 0, which is the five row filters");

        yield return Case(
            "an unknown interlace method",
            (Whole() with { Interlace = 3 }).Build(),
            "its header names interlace method 3; PNG defines only 0 (none) and 1 (Adam7)");

        yield return Case(
            "IDAT chunks that are not consecutive",
            (Whole() with { AfterIdat = [("tEXt", "Title\0a picture"u8.ToArray()), ("IDAT", [])] }).Build(),
            "its IDAT chunks are not consecutive, which the specification requires");

        yield return Case(
            "no IDAT",
            (Whole() with { WithIdat = false }).Build(),
            "it holds no IDAT chunk, so it holds no pixels");

        yield return Case(
            "no IEND",
            (Whole() with { WithIend = false }).Build(),
            "it ends without the IEND chunk every PNG closes with");

        yield return Case(
            "an unknown critical chunk",
            (Whole() with { BeforeIdat = [("CRIT", [1, 2, 3])] }).Build(),
            "chunk CRIT is critical and not one this engine knows");

        // Where a copy that failed part way through leaves a file: the last chunk declares bytes the file no
        // longer holds, or ends inside the eight bytes of its own header.
        yield return Case(
            "a chunk cut off inside its data",
            CutTo(Whole().Build(), SignatureAndHeader + ChunkHeader + 2),
            "and the file ends inside them");

        yield return Case(
            "a chunk cut off inside its header",
            CutTo(Whole().Build(), SignatureAndHeader + 3),
            "a chunk's header needs eight bytes, and the file ends after 3 of them");

        yield return Case(
            "a corrupt deflate stream",
            (Whole() with { CorruptDeflate = true }).Build(),
            "its compressed pixel data is damaged, or carries a check value that does not match it");

        yield return Case(
            "a wrong check value",
            (Whole() with { WrongCheckValue = true }).Build(),
            "its compressed pixel data is damaged, or carries a check value that does not match it");

        // The one damage .NET reports as a ZLibException, which is an IOException and not the
        // InvalidDataException every other damaged stream throws.
        yield return Case(
            "a zlib header that declares a preset dictionary",
            (Whole() with { PresetDictionary = true }).Build(),
            "its compressed pixel data is damaged, or carries a check value that does not match it");

        yield return Case(
            "a filter byte PNG does not define",
            (Whole() with { RowFilters = [0, 5] }).Build(),
            "a row is filtered 5; PNG has five row filters, 0 to 4");

        yield return Case(
            "inflated data shorter than the header implies",
            (Whole() with { DeclaredHeight = 4 }).Build(),
            "its inflated pixel data is shorter than its header implies: 4 rows of 17 bytes, 68 in all");

        yield return Case(
            "inflated data longer than the header implies",
            (Whole() with { DeclaredHeight = 2 }).Build(),
            "its inflated pixel data is longer than its header implies: 2 rows of 17 bytes, 34 in all");
    }

    /// <summary>
    /// A whole, legal picture, which every case below damages in exactly one way. Four by three pixels, so a
    /// row is 17 bytes with its filter byte and the whole picture is one small IDAT; the pixel values do not
    /// matter to a refusal, only the shape of the file around them.
    /// </summary>
    private static PngBytes Whole() => new()
    {
        Width = 4,
        Height = 3,
        ColourType = PngBytes.TruecolourWithAlpha,
        Pixels = new byte[4 * 3 * 4],
    };

    private static byte[] WithByteChanged(byte[] file, int at, byte to)
    {
        file[at] = to;
        return file;
    }

    private static byte[] CutTo(byte[] file, int bytes) => file[..bytes];

    private static TestCaseData Case(string fault, byte[] file, string says) =>
        new TestCaseData(file, says).SetArgDisplayNames(fault);
}
