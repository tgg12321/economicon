// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A pack is a folder or a zip archive, and the two must be one thing to every later stage: the same
/// manifest, the same files in the same order and the same bytes (goal, *Folders and archives*). An archive
/// a player shared is untrusted input, so every limit is counted on the bytes that actually arrive and a
/// broken archive is an error, never a crash (design section 8).
/// </summary>
public class ZipPackTests
{
    private const string Pack = "testpack";

    private const string Archive = "testpack.zip";

    private static readonly string[] OnlyTheTestPack = [Pack];

    private static readonly string[] OnlyGoods = ["defs/goods.json"];

    private static readonly string[] SortedFiles =
        ["Zeta.json", "alpha.json", "defs/buildings/mill.json", "defs/goods.json", PackManifest.FileName];

    // Small enough that a hostile archive costs a test nothing, and far enough apart that one limit stopping
    // a read can never be mistaken for another.
    private static readonly ContentLimits SmallLimits = new()
    {
        MaxFileBytes = 4096,
        MaxUnpackedBytes = 10_000,
        MaxEntries = 8,
        MaxCompressionRatio = 10,
        RatioCountsPastBytes = 512,
    };

    [Test]
    public void Open_TheSamePackAsAFolderAndAsAnArchive_GivesTheSameManifestFilesAndBytes()
    {
        // The test that makes the two kinds one thing. Both are built here from the same bytes, so neither a
        // checkout's line ends nor a file system's order can make them differ (goal, *Line ends in test files*).
        var files = PackFiles();
        using var folder = TestFolder.Create();
        foreach (var file in files)
        {
            folder.WriteBytes(file.Path, file.Bytes);
        }

        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.Of(files));
        using var asFolder = OpenFolderWithoutFault(folder);
        using var asZip = OpenWithoutFault(holder);

        var fromFolder = PackManifest.ReadFrom(asFolder);
        var fromZip = PackManifest.ReadFrom(asZip);

        Assert.That(asZip.Files, Is.EqualTo(SortedFiles).AsCollection);
        Assert.That(asZip.Files, Is.EqualTo(asFolder.Files).AsCollection);
        Assert.That(fromZip.Error, Is.Null);
        Assert.That(fromZip.Manifest!.Id, Is.EqualTo(fromFolder.Manifest!.Id));
        Assert.That(fromZip.Manifest.Version, Is.EqualTo(fromFolder.Manifest.Version));
        Assert.That(fromZip.Manifest.GameVersions, Is.EqualTo(fromFolder.Manifest.GameVersions));
        Assert.That(fromZip.Manifest.IdWhere, Is.EqualTo(fromFolder.Manifest.IdWhere));
        foreach (var path in asZip.Files)
        {
            Assert.That(
                asZip.Read(path).Bytes.ToArray(),
                Is.EqualTo(asFolder.Read(path).Bytes.ToArray()),
                $"the two kinds gave different bytes for '{path}'");
        }
    }

    // A host may close its packs and run the code they carried afterwards (src/Economicon.Cli/ScenarioCode.cs
    // does), and that code may ask for a file at any time. A closed archive holds nothing, so a read there
    // threw an exception out of the pack where a folder's read quietly went on. Both kinds answer one fault
    // now, naming the pack and the file (work/m6-mod-loader/goal.md, T9).
    [Test]
    public void Read_AfterThePackWasClosed_GivesTheSameContentErrorForBothKinds()
    {
        var files = PackFiles();
        using var folder = TestFolder.Create();
        foreach (var file in files)
        {
            folder.WriteBytes(file.Path, file.Bytes);
        }

        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.Of(files));
        var asFolder = OpenFolderWithoutFault(folder);
        var asZip = OpenWithoutFault(holder);
        asFolder.Dispose();
        asZip.Dispose();

        var fromFolder = asFolder.Read("defs/goods.json");
        var fromZip = asZip.Read("defs/goods.json");

        Assert.Multiple(() =>
        {
            Assert.That(fromZip.Error?.Kind, Is.EqualTo(ContentErrorKind.FileUnreadable));
            Assert.That(fromZip.Error?.Where, Is.EqualTo(new ContentLocation(Pack, "defs/goods.json", 0, 0)));
            Assert.That(fromFolder.Error, Is.EqualTo(fromZip.Error));
        });
    }

    [Test]
    public void Open_WithNoArchiveAtThePath_GivesAContentErrorRatherThanAnException()
    {
        using var holder = TestFolder.Create();

        var opened = ZipPack.Open(Pack, System.IO.Path.Combine(holder.Path, "not-there.zip"));

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.PackNotFound));
        Assert.That(opened.Error?.Ids, Is.EqualTo(OnlyTheTestPack).AsCollection);
    }

    [Test]
    [TestCase("noise", TestName = "Open_WhatIsNotAnArchive_GivesAContentError(bytes that are not an archive)")]
    [TestCase("truncated", TestName = "Open_WhatIsNotAnArchive_GivesAContentError(truncated)")]
    [TestCase("empty", TestName = "Open_WhatIsNotAnArchive_GivesAContentError(an empty file)")]
    public void Open_WhatIsNotAnArchive_GivesAContentErrorRatherThanAnException(string how)
    {
        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, BrokenArchive(how));

        var opened = ZipPack.Open(Pack, holder.PathOf(Archive));

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.ArchiveCorrupt));
        Assert.That(opened.Error?.Where, Is.EqualTo(new ContentLocation(Pack, string.Empty, 0, 0)));
    }

    [Test]
    public void Open_WithMoreEntriesThanTheLimit_IsRefusedNamingTheLimit()
    {
        using var holder = TestFolder.Create();
        var limit = new ContentLimits().MaxEntries;
        holder.WriteBytes(Archive, TestZip.OfManyEntries(limit + 1));

        var opened = ZipPack.Open(Pack, holder.PathOf(Archive));

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.TooManyEntries));
        Assert.That(opened.Error?.Message, Does.Contain(limit.ToString(CultureInfo.InvariantCulture)));
    }

    [Test]
    public void Open_WithAsManyEntriesAsTheLimit_IsRead()
    {
        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.OfManyEntries(SmallLimits.MaxEntries));

        using var pack = OpenWithoutFault(holder);

        Assert.That(pack.Files, Has.Length.EqualTo(SmallLimits.MaxEntries));
    }

    [Test]
    // An entry name that climbs out of the pack, names the host file system, or no pack could hold. A zip
    // keeps any of these, so the reader is what refuses them (goal, *Folders and archives*).
    [TestCase("../out.json", TestName = "Open_WithAnEntryNameNoPackCouldHold_IsRefused(climbing out)")]
    [TestCase("defs/../../secret.json", TestName = "Open_WithAnEntryNameNoPackCouldHold_IsRefused(climbing out of a folder)")]
    [TestCase("/absolute.json", TestName = "Open_WithAnEntryNameNoPackCouldHold_IsRefused(absolute)")]
    [TestCase("C:/windows.json", TestName = "Open_WithAnEntryNameNoPackCouldHold_IsRefused(a drive letter)")]
    [TestCase("defs\\goods.json", TestName = "Open_WithAnEntryNameNoPackCouldHold_IsRefused(a backslash)")]
    [TestCase("defs//goods.json", TestName = "Open_WithAnEntryNameNoPackCouldHold_IsRefused(an empty folder name)")]
    [TestCase("defs/go\u0000ds.json", TestName = "Open_WithAnEntryNameNoPackCouldHold_IsRefused(a control character)")]
    public void Open_WithAnEntryNameNoPackCouldHold_IsRefusedNamingThePackAndThePath(string name)
    {
        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.OfNames("defs/goods.json", name));

        var opened = ZipPack.Open(Pack, holder.PathOf(Archive));

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.PathNotInsidePack));
        Assert.That(opened.Error?.Where, Is.EqualTo(new ContentLocation(Pack, name, 0, 0)));
    }

    [Test]
    public void Open_WithTwoEntriesAtOnePath_IsRefusedNamingBoth()
    {
        // A folder cannot hold one path twice, so an archive that does would read as a pack no folder could
        // be, and which of the two a path means would depend on the reader.
        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.OfNames("defs/goods.json", "defs/goods.json"));

        var opened = ZipPack.Open(Pack, holder.PathOf(Archive));

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.PathTwiceInPack));
        Assert.That(opened.Error?.Where, Is.EqualTo(new ContentLocation(Pack, "defs/goods.json", 0, 0)));
        Assert.That(opened.Error?.Also, Is.EqualTo(new ContentLocation(Pack, "defs/goods.json", 0, 0)));
    }

    [Test]
    public void Open_WithTwoEntryNamesDifferingOnlyInCase_IsRefusedNamingBoth()
    {
        // The same rule a folder pack follows, so the pack reads the same on Windows, Linux and macOS.
        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.OfNames("defs/goods.json", "defs/Goods.json"));

        var opened = ZipPack.Open(Pack, holder.PathOf(Archive));

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.PathsDifferOnlyInCase));
        Assert.That(opened.Error?.Where, Is.EqualTo(new ContentLocation(Pack, "defs/Goods.json", 0, 0)));
        Assert.That(opened.Error?.Also, Is.EqualTo(new ContentLocation(Pack, "defs/goods.json", 0, 0)));
    }

    [Test]
    public void Open_WithTheFolderEntriesEveryZipToolWrites_ListsOnlyTheFiles()
    {
        // 7-Zip, Explorer and most other tools write an entry for each folder. A folder pack lists no
        // folders, so neither does an archive, or the two kinds would differ on every pack ever zipped.
        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.OfNames("defs/", "defs/goods.json", "art/"));

        using var pack = OpenWithoutFault(holder);

        Assert.That(pack.Files, Is.EqualTo(OnlyGoods).AsCollection);
    }

    [Test]
    public void Read_WithAnEntryPastTheFileLimit_StopsAtTheLimitAndNamesIt()
    {
        // Stored, not compressed, so the bytes the archive holds are the bytes it unpacks to and the file
        // size is what stops the read rather than the compression ratio.
        using var holder = TestFolder.Create();
        var tooBig = new byte[SmallLimits.MaxFileBytes + 1];
        Array.Fill(tooBig, (byte)'x');
        holder.WriteBytes(Archive, TestZip.StoredOf(("art/atlas.png", tooBig)));
        using var pack = OpenWithoutFault(holder);

        var read = pack.Read("art/atlas.png");

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.FileTooLarge));
        Assert.That(
            read.Error?.Message,
            Does.Contain(SmallLimits.MaxFileBytes.ToString(CultureInfo.InvariantCulture)));
        Assert.That(read.Bytes.Length, Is.Zero);
    }

    [Test]
    public void Read_WithHeadersDeclaringASizeFarPastTheLimit_ReadsTheBytesThatActuallyArrive()
    {
        // The hostile case the limits are counted for: the headers claim four gigabytes. A reader that
        // trusted them would refuse a file of eleven bytes.
        using var holder = TestFolder.Create();
        var bytes = Encoding.UTF8.GetBytes("{ \"a\": 1 }");
        holder.WriteBytes(Archive, TestZip.DeclaringUnpackedSize(TestZip.Of(("defs/goods.json", bytes)), 4_000_000_000));
        using var pack = OpenWithoutFault(holder);

        var read = pack.Read("defs/goods.json");

        Assert.That(read.Error, Is.Null);
        Assert.That(read.Bytes.ToArray(), Is.EqualTo(bytes));
    }

    [Test]
    public void Read_WithHeadersDeclaringLessThanTheEntryHolds_GivesNoMoreThanWhatArrives()
    {
        // The other direction of the same lie. The platform's reader stops an entry at the size it declares
        // (measured: tmp/t5 probe), so a header lying downwards can only lose bytes, never smuggle them
        // past a limit - and what is counted is still what arrived.
        using var holder = TestFolder.Create();
        var twiceTheLimit = TestZip.Incompressible(SmallLimits.MaxFileBytes * 2);
        holder.WriteBytes(
            Archive,
            TestZip.DeclaringUnpackedSize(TestZip.StoredOf(("art/atlas.png", twiceTheLimit)), 10));
        using var pack = OpenWithoutFault(holder);

        var read = pack.Read("art/atlas.png");

        Assert.That(read.Bytes.Length, Is.LessThanOrEqualTo(SmallLimits.MaxFileBytes));
        Assert.That(
            read.Error,
            Is.Null.Or.Property(nameof(ContentError.Kind)).EqualTo(ContentErrorKind.FileTooLarge));
    }

    [Test]
    public void Read_WithThePackUnpackingPastTheArchiveLimit_StopsAtTheLimitAndNamesIt()
    {
        using var holder = TestFolder.Create();
        var block = new byte[SmallLimits.MaxFileBytes];
        Array.Fill(block, (byte)'x');
        holder.WriteBytes(
            Archive,
            TestZip.StoredOf(("a.bin", block), ("b.bin", block), ("c.bin", block)));
        using var pack = OpenWithoutFault(holder);

        Assert.That(pack.Read("a.bin").Error, Is.Null);
        Assert.That(pack.Read("b.bin").Error, Is.Null);
        var third = pack.Read("c.bin");

        Assert.That(third.Error?.Kind, Is.EqualTo(ContentErrorKind.ArchiveTooLarge));
        Assert.That(
            third.Error?.Message,
            Does.Contain(SmallLimits.MaxUnpackedBytes.ToString(CultureInfo.InvariantCulture)));
        Assert.That(third.Bytes.Length, Is.Zero);
    }

    [Test]
    public void Read_TheSameFileAgain_CountsItsBytesTowardsThePackOnlyOnce()
    {
        // What the limit bounds is the pack, not how often a stage reads it: the layered lookup and the def
        // loader may each ask for one file.
        using var holder = TestFolder.Create();
        var block = new byte[SmallLimits.MaxFileBytes];
        Array.Fill(block, (byte)'x');
        holder.WriteBytes(Archive, TestZip.StoredOf(("a.bin", block), ("b.bin", block)));
        using var pack = OpenWithoutFault(holder);

        for (var again = 0; again < 4; again++)
        {
            Assert.That(pack.Read("a.bin").Error, Is.Null);
        }

        Assert.That(pack.Read("b.bin").Error, Is.Null);
    }

    [Test]
    public void Read_WithAnEntryCompressingBetterThanTheRatio_IsRefusedNamingTheRatio()
    {
        // A pack bomb: a few bytes of archive that unpack to far more. The ratio is judged on the packed
        // bytes actually consumed, so an archive cannot hide behind the sizes it declares.
        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.Of(("zeros.bin", new byte[SmallLimits.MaxFileBytes])));
        using var pack = OpenWithoutFault(holder);

        var read = pack.Read("zeros.bin");

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.CompressesTooWell));
        Assert.That(
            read.Error?.Message,
            Does.Contain(SmallLimits.MaxCompressionRatio.ToString(CultureInfo.InvariantCulture)));
        Assert.That(read.Bytes.Length, Is.Zero);
    }

    [Test]
    public void Read_WithASmallFileThatCompressesFarBetterThanTheRatio_IsRead()
    {
        // A short file of repeated bytes beats any ratio honestly and costs nothing, so the ratio only
        // decides about entries already large enough to matter.
        using var holder = TestFolder.Create();
        var repeated = new byte[SmallLimits.RatioCountsPastBytes];
        holder.WriteBytes(Archive, TestZip.Of(("defs/goods.json", repeated)));
        using var pack = OpenWithoutFault(holder);

        var read = pack.Read("defs/goods.json");

        Assert.That(read.Error, Is.Null);
        Assert.That(read.Bytes.Length, Is.EqualTo(repeated.Length));
    }

    [Test]
    public void Read_WithAnEntryWhosePackedBytesAreCorrupt_GivesAContentErrorRatherThanAnException()
    {
        using var holder = TestFolder.Create();
        // Bytes deflate cannot shrink, so the entry's packed bytes are a long enough run to break without
        // touching the archive's own structure: a corrupt entry, not a corrupt archive.
        var archive = TestZip.Of(("defs/goods.json", TestZip.Incompressible(4000)));
        holder.WriteBytes(Archive, TestZip.WithBrokenPackedBytes(archive, "defs/goods.json"));
        using var pack = OpenWithoutFault(holder);

        var read = pack.Read("defs/goods.json");

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.ArchiveCorrupt));
        Assert.That(read.Error?.Where, Is.EqualTo(new ContentLocation(Pack, "defs/goods.json", 0, 0)));
    }

    [Test]
    public void Read_WithAPathTheArchiveDoesNotHold_GivesAContentErrorRatherThanAnException()
    {
        using var holder = TestFolder.Create();
        holder.WriteBytes(Archive, TestZip.OfNames("defs/goods.json"));
        using var pack = OpenWithoutFault(holder);

        var read = pack.Read("defs/missing.json");

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
    }

    private static byte[] BrokenArchive(string how) => how switch
    {
        "noise" => Encoding.UTF8.GetBytes(new string('q', 5000)),
        "truncated" => TestZip.TruncatedToHalf(TestZip.OfManyEntries(40)),
        "empty" => [],
        _ => throw new ArgumentOutOfRangeException(nameof(how), how, "no such broken archive"),
    };

    private static (string Path, byte[] Bytes)[] PackFiles()
    {
        // Written in an order no sort would produce, with both line ends in one file, so a pack that came
        // back in the archive's own order or that touched a byte fails the comparison.
        var manifest = $$"""
            {
              "id": "{{Pack}}",
              "version": "1.4.2",
              "gameVersions": "[1.0.0,2.0.0)"
            }
            """;
        return
        [
            ("defs/goods.json", Encoding.UTF8.GetBytes("{ \"grain\": 1 }\r\n{ \"iron\": 2 }\n")),
            ("alpha.json", Encoding.UTF8.GetBytes("{ \"a\": 1 }")),
            ("defs/buildings/mill.json", Encoding.UTF8.GetBytes("{ \"mill\": \"é\" }")),
            ("Zeta.json", Encoding.UTF8.GetBytes("{}")),
            (PackManifest.FileName, Encoding.UTF8.GetBytes(manifest)),
        ];
    }

    private static ZipPack OpenWithoutFault(TestFolder holder)
    {
        var opened = ZipPack.Open(Pack, holder.PathOf(Archive), SmallLimits);
        Assert.That(opened.Error, Is.Null, "expected no fault but got one");
        return (ZipPack)opened.Pack!;
    }

    private static FolderPack OpenFolderWithoutFault(TestFolder folder)
    {
        var opened = FolderPack.Open(Pack, folder.Path, SmallLimits);
        Assert.That(opened.Error, Is.Null, "expected no fault but got one");
        return (FolderPack)opened.Pack!;
    }
}
