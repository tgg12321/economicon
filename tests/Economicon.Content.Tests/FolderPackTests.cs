// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A pack is a folder of files, and every machine must see the same files under the same names in the same
/// order (goal, *Different machines, different file systems*). Nothing outside the folder is ever read.
/// </summary>
public class FolderPackTests
{
    private const string Pack = "testpack";

    private static readonly int Limit = new ContentLimits().MaxFileBytes;

    private static readonly string[] OnlyTheTestPack = [Pack];

    private static readonly string[] OnlyGoods = ["defs/goods.json"];

    // Ordinal order, which puts a capital before a lower-case letter: a list sorted the way a person reads
    // names would start with "alpha.json".
    private static readonly string[] SortedFiles =
        ["Zeta.json", "alpha.json", "defs/buildings/mill.json", "defs/goods.json"];

    [Test]
    public void Open_WithFilesInFolders_ListsThemRelativeToTheRootInOrdinalOrder()
    {
        using var folder = TestFolder.Create();
        // Written in an order no sort would produce, so a list that came back in creation order fails here.
        folder.Write("defs/goods.json", "{}");
        folder.Write("alpha.json", "{}");
        folder.Write("defs/buildings/mill.json", "{}");
        folder.Write("Zeta.json", "{}");

        var pack = OpenWithoutFault(folder);

        Assert.That(pack.Files, Is.EqualTo(SortedFiles).AsCollection);
    }

    [Test]
    public void Read_WithAListedPath_GivesExactlyThatFilesBytes()
    {
        using var folder = TestFolder.Create();
        var bytes = Encoding.UTF8.GetBytes("{ \"a\": 1 }\r\né");
        folder.WriteBytes("defs/goods.json", bytes);
        var pack = OpenWithoutFault(folder);

        var read = pack.Read("defs/goods.json");

        Assert.That(read.Error, Is.Null);
        Assert.That(read.Bytes.ToArray(), Is.EqualTo(bytes));
    }

    [Test]
    public void Read_WithTheFileHeldOpenByAnotherWriter_GivesAContentErrorRatherThanAnException()
    {
        using var folder = TestFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var pack = OpenWithoutFault(folder);
        // What a hot reload reads: an editor or a backup tool can still hold the file it just wrote.
        using var held = new FileStream(
            folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Write, FileShare.None);

        var read = pack.Read("defs/goods.json");

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.FileUnreadable));
        Assert.That(read.Error?.Where, Is.EqualTo(new ContentLocation(Pack, "defs/goods.json", 0, 0)));
    }

    [Test]
    public void Read_WithAPathThePackDoesNotHave_GivesAContentErrorRatherThanAnException()
    {
        using var folder = TestFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var pack = OpenWithoutFault(folder);

        var read = pack.Read("defs/missing.json");

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
        Assert.That(read.Error?.Where, Is.EqualTo(new ContentLocation(Pack, "defs/missing.json", 0, 0)));
    }

    [Test]
    public void Read_WithAPathThatDiffersOnlyInCase_GivesAContentError()
    {
        // The comparison rule is ordinal and case-sensitive on every machine, so a mod that asks for
        // "Defs/Goods.json" is told it is not there rather than getting a file on Windows and nothing on Linux.
        using var folder = TestFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var pack = OpenWithoutFault(folder);

        var read = pack.Read("Defs/Goods.json");

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
    }

    [Test]
    public void Open_WithNoFolderAtTheRoot_GivesAContentErrorRatherThanAnException()
    {
        using var folder = TestFolder.Create();

        var opened = FolderPack.Open(Pack, System.IO.Path.Combine(folder.Path, "not-there"));

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.PackNotFound));
        Assert.That(opened.Error?.Ids, Is.EqualTo(OnlyTheTestPack).AsCollection);
    }

    [Test]
    // A path that climbs out of the pack, names the host file system, or is not a pack path at all. Each one
    // would otherwise reach a file the pack does not own, or name a file only one operating system can hold.
    [TestCase("..", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(the parent folder)")]
    [TestCase("defs/../../secret.json", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(climbing out)")]
    [TestCase("./goods.json", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(this folder)")]
    [TestCase("/absolute.json", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(absolute)")]
    [TestCase("C:/windows.json", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(a drive letter)")]
    [TestCase("defs\\goods.json", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(a backslash)")]
    [TestCase("", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(empty)")]
    [TestCase("defs//goods.json", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(an empty folder name)")]
    [TestCase("defs/", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(a folder, not a file)")]
    [TestCase("defs/go\u0000ds.json", TestName = "Read_WithAPathThatIsNotInsideThePack_IsRefused(a control character)")]
    public void Read_WithAPathThatIsNotInsideThePack_IsRefusedNamingThePackAndThePath(string path)
    {
        using var folder = TestFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var pack = OpenWithoutFault(folder);

        var read = pack.Read(path);

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.PathNotInsidePack));
        Assert.That(read.Error?.Where, Is.EqualTo(new ContentLocation(Pack, path, 0, 0)));
    }

    [Test]
    public void Read_WithAPathLongerThanThePackPathLimit_IsRefusedRatherThanReachingTheFileSystem()
    {
        // Windows cannot open a path much past 260 characters, so a pack whose files are reachable on every
        // machine is one whose paths stay well inside that; a longer one must never reach the file system.
        using var folder = TestFolder.Create();
        var pack = OpenWithoutFault(folder);

        var read = pack.Read(new string('a', ContentLimits.MaxPathLength + 1) + ".json");

        Assert.That(read.Error?.Kind, Is.EqualTo(ContentErrorKind.PathNotInsidePack));
    }

    [Test]
    public void Open_WithAFolderLinkPointingOutsideThePack_IsRefusedNamingThePackAndThePath()
    {
        // A junction on Windows, where a symbolic link needs a privilege this PC does not hold, and a
        // symbolic link on Linux and macOS: the test makes one on every machine and never skips.
        using var outside = TestFolder.Create();
        outside.Write("secret.json", "{\"secret\": 1}");
        using var folder = TestFolder.Create();
        folder.Write("defs/goods.json", "{}");
        folder.LinkFolder("defs/elsewhere", outside.Path);

        var opened = FolderPack.Open(Pack, folder.Path);

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.PackHoldsLink));
        Assert.That(opened.Error?.Where, Is.EqualTo(new ContentLocation(Pack, "defs/elsewhere", 0, 0)));
    }

    [Test]
    public void Open_WithANameThePackPathRuleForbids_IsRefused()
    {
        // A backslash is an ordinary character in a Linux file name and a separator on Windows, so a pack
        // holding one could not be read the same way twice. Windows refuses to make the file at all, which is
        // the same answer by another route: the test asks the file system which world it is in rather than
        // skipping.
        using var folder = TestFolder.Create();
        folder.Write("defs/goods.json", "{}");
        if (!folder.TryWriteAwkwardName("defs/go\\ods.json"))
        {
            Assert.That(OpenWithoutFault(folder).Files, Is.EqualTo(OnlyGoods).AsCollection);
            return;
        }

        var opened = FolderPack.Open(Pack, folder.Path);

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.PathNotInsidePack));
    }

    [Test]
    public void Open_WithTwoPathsDifferingOnlyInCase_IsRefusedNamingBoth()
    {
        // Only Linux can hold both: Windows and macOS fold the second name onto the first, and then the pack
        // has one file and reads the same everywhere. Where both can exist, the pack must refuse them, or the
        // same pack would hold two files on one machine and one on another.
        using var folder = TestFolder.Create();
        if (!folder.HoldsBothCasesOf("defs/goods.json", "defs/Goods.json"))
        {
            Assert.That(OpenWithoutFault(folder).Files, Is.EqualTo(OnlyGoods).AsCollection);
            return;
        }

        var opened = FolderPack.Open(Pack, folder.Path);

        Assert.That(opened.Pack, Is.Null);
        Assert.That(opened.Error?.Kind, Is.EqualTo(ContentErrorKind.PathsDifferOnlyInCase));
        // Ordinal order reaches the capital first, so that is the path the error leads with and the other
        // is the one it also names - the same way round on every machine.
        Assert.That(opened.Error?.Where, Is.EqualTo(new ContentLocation(Pack, "defs/Goods.json", 0, 0)));
        Assert.That(opened.Error?.Also, Is.EqualTo(new ContentLocation(Pack, "defs/goods.json", 0, 0)));
    }

    [Test]
    // Slow: the file is made by setting its length rather than by writing 64 MB of bytes, which costs about
    // 40 ms on the owner's PC, but a build runner's disk took 1.1 s for it - past the fast tier's limit.
    [Category("Slow")]
    [TestCase(0, false, TestName = "Read_WithAFileAtTheFileSizeLimit_ReadsIt")]
    [TestCase(1, true, TestName = "Read_WithAFileOverTheFileSizeLimit_StopsAtTheLimitAndNamesIt")]
    public void Read_WithAFileTheSizeOfTheLimit_StopsOnlyWhenItIsOver(int overTheLimit, bool refused)
    {
        using var folder = TestFolder.Create();
        folder.WriteEmptyOfLength("art/atlas.png", Limit + overTheLimit);
        var pack = OpenWithoutFault(folder);

        var read = pack.Read("art/atlas.png");

        Assert.That(read.Error?.Kind, Is.EqualTo(refused ? ContentErrorKind.FileTooLarge : null));
        Assert.That(
            read.Error?.Message ?? Limit.ToString(CultureInfo.InvariantCulture),
            Does.Contain(Limit.ToString(CultureInfo.InvariantCulture)));
        Assert.That(read.Bytes.Length, Is.EqualTo(refused ? 0 : Limit));
    }

    private static FolderPack OpenWithoutFault(TestFolder folder)
    {
        var opened = FolderPack.Open(Pack, folder.Path);
        Assert.That(opened.Error, Is.Null, "expected no fault but got one");
        return (FolderPack)opened.Pack!;
    }
}
