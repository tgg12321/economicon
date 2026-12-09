// SPDX-License-Identifier: AGPL-3.0-only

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

    private static readonly string[] OnlyTheTestPack = [Pack];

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

    private static FolderPack OpenWithoutFault(TestFolder folder)
    {
        var opened = FolderPack.Open(Pack, folder.Path);
        Assert.That(opened.Error, Is.Null, "expected no fault but got one");
        return opened.Pack!;
    }
}
