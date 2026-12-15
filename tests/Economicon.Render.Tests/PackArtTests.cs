// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// No GPU and no frames here: this is the work the renderer's loading thread does before a pixel reaches a
// device, which is reading a texture's picture out of the packs a load has.
public class PackArtTests
{
    private static readonly NamespacedId Stone = new("base:stone");

    private readonly List<ContentPack> _opened = [];
    private string _folder = string.Empty;

    [SetUp]
    public void CreateTheFolder() =>
        _folder = Directory.CreateTempSubdirectory("economicon-pack-art-").FullName;

    [TearDown]
    public void CloseThePacks()
    {
        foreach (var pack in _opened)
        {
            pack.Dispose();
        }

        _opened.Clear();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public void Open_ForAnIdOnePackHoldsTheArtFor_GivesThatPacksPicture()
    {
        var art = new PackArt(ContentLookup.Of([FolderPack(
            "base", ("art/base/stone.png", PictureOf(2, 1, [10, 20, 30, 255, 40, 50, 60, 255])))]));

        var file = art.Open(Stone);

        using (file.Bytes)
        {
            Assert.Multiple(() =>
            {
                Assert.That(file.Pack, Is.EqualTo("base"));
                Assert.That(file.Name, Is.EqualTo("art/base/stone.png"));
                Assert.That(PixelsOf(file), Is.EqualTo(new byte[] { 10, 20, 30, 255, 40, 50, 60, 255 }));
            });
        }
    }

    [Test]
    public void Open_ForAnIdALaterPackAlsoHoldsTheArtFor_GivesTheLaterPacksPictureAndNamesThatPack()
    {
        var art = new PackArt(ContentLookup.Of(
        [
            FolderPack("base", ("art/base/stone.png", PictureOf(1, 1, [10, 20, 30, 255]))),
            FolderPack("mod", ("art/base/stone.png", PictureOf(1, 1, [200, 100, 50, 255]))),
        ]));

        var file = art.Open(Stone);

        using (file.Bytes)
        {
            Assert.Multiple(() =>
            {
                Assert.That(file.Pack, Is.EqualTo("mod"));
                Assert.That(PixelsOf(file), Is.EqualTo(new byte[] { 200, 100, 50, 255 }));
            });
        }
    }

    [Test]
    public void Open_ForTheSameArtInAFolderPackAndInAZipPack_GivesTheSamePixels()
    {
        var picture = PictureOf(2, 2, [1, 2, 3, 255, 4, 5, 6, 128, 7, 8, 9, 0, 10, 11, 12, 255]);
        var fromFolder = new PackArt(ContentLookup.Of([FolderPack("base", ("art/base/stone.png", picture))]));
        var fromZip = new PackArt(ContentLookup.Of([ZipPack("base", ("art/base/stone.png", picture))]));

        var folderFile = fromFolder.Open(Stone);
        var zipFile = fromZip.Open(Stone);

        using (folderFile.Bytes)
        using (zipFile.Bytes)
        {
            Assert.That(PixelsOf(zipFile), Is.EqualTo(PixelsOf(folderFile)));
        }
    }

    [Test]
    public void Open_ForAnIdNoPackHoldsTheArtFor_ThrowsNamingTheIdAndThePathItLookedFor()
    {
        var art = new PackArt(ContentLookup.Of([FolderPack("base", ("art/base/timber.png", PictureOf(1, 1, [1, 2, 3, 4])))]));

        var missing = Assert.Throws<ContentException>(() => art.Open(Stone));

        Assert.Multiple(() =>
        {
            Assert.That(missing!.Message, Does.Contain("base:stone").And.Contain("art/base/stone.png"));
            Assert.That(missing.Error.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
            Assert.That(missing.Error.Where.Path, Is.EqualTo("art/base/stone.png"));
        });
    }

    [Test]
    public void Open_ForArtPastThePacksOwnLimitOnAFile_ThrowsNamingThePackAndTheFile()
    {
        var picture = PictureOf(2, 1, [10, 20, 30, 255, 40, 50, 60, 255]);
        var art = new PackArt(ContentLookup.Of([FolderPack(
            "base", new ContentLimits { MaxFileBytes = picture.Length - 1 }, ("art/base/stone.png", picture))]));

        var refused = Assert.Throws<ContentException>(() => art.Open(Stone));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Error.Kind, Is.EqualTo(ContentErrorKind.FileTooLarge));
            Assert.That(refused.Error.Where.Pack, Is.EqualTo("base"));
            Assert.That(refused.Error.Where.Path, Is.EqualTo("art/base/stone.png"));
            Assert.That(refused.Message, Does.Contain("base:stone"));
        });
    }

    private ContentPack FolderPack(string pack, params (string Path, byte[] Bytes)[] files) =>
        this.FolderPack(pack, limits: null, files);

    private ContentPack FolderPack(string pack, ContentLimits? limits, params (string Path, byte[] Bytes)[] files)
    {
        var root = Path.Combine(_folder, pack);
        foreach (var (path, bytes) in files)
        {
            var file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }

        return Opened(Economicon.Content.FolderPack.Open(pack, root, limits));
    }

    private ContentPack ZipPack(string pack, params (string Path, byte[] Bytes)[] files)
    {
        var path = Path.Combine(_folder, pack + ".zip");
        using (var archive = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
        {
            foreach (var (entry, bytes) in files)
            {
                using var writing = archive.CreateEntry(entry).Open();
                writing.Write(bytes);
            }
        }

        return Opened(Economicon.Content.ZipPack.Open(pack, path));
    }

    private ContentPack Opened(PackOpenResult result)
    {
        Assert.That(result.Error, Is.Null, "the test's own pack has to open");
        _opened.Add(result.Pack!);
        return result.Pack!;
    }

    private static byte[] PictureOf(int width, int height, byte[] pixels)
    {
        using var file = new MemoryStream();
        new PngEncoder().WriteRgba(file, width, height, pixels);
        return file.ToArray();
    }

    private static byte[] PixelsOf(ArtFile file) =>
        new PngDecoder().Read(file.Bytes, file.Name).Pixels.ToArray();
}
