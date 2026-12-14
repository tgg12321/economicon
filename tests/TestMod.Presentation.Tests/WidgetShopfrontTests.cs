// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The stand-in presentation mod drawing pictures that come out of content packs (goal.md *Moddability*):
/// the base pack ships the shopfront's sign, a data mod pack ships a sign of its own at the same path and a
/// banner besides, and what the GPU drew is read back here, so a texture the layered lookup resolves to the
/// wrong pack's file fails.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class WidgetShopfrontTests
{
    // Solid pictures, so any pixel of a drawn sign is the pack's own colour: the base pack's sign, the mod
    // pack's replacement for it, and the mod pack's own banner.
    private static readonly Rgba BasePackSign = new(0, 112, 224, 255);
    private static readonly Rgba ModPackSign = new(224, 160, 32, 255);
    private static readonly Rgba ModPackBanner = new(32, 192, 96, 255);

    // The pictures reach the GPU on the renderer's own upload thread, a bounded share a frame, so the first
    // frames have nothing to draw from. The cap turns an upload that never finishes into a failed test
    // rather than a test that hangs.
    private const int MostUploadFrames = 200;

    private string _packs = string.Empty;
    private ImmutableArray<ContentPack> _loaded;
    private App _app = null!;
    private JsonLinesLog _log = null!;
    private WidgetShopfront _shopfront = null!;
    private byte[] _pixels = [];

    [OneTimeSetUp]
    public void OpenThePacksAndCarryTheirPicturesToTheGpu()
    {
        _packs = Directory.CreateTempSubdirectory("economicon-widget-shopfront-").FullName;
        _loaded =
        [
            PackOf("base", (ArtPathOf(WidgetShopfront.Sign), BasePackSign)),
            PackOf(
                "testmod",
                (ArtPathOf(WidgetShopfront.Sign), ModPackSign),
                (ArtPathOf(WidgetShopfront.Banner), ModPackBanner)),
        ];

        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _shopfront = new WidgetShopfront(_app, _log, ContentLookup.Of(_loaded));
        _pixels = new byte[WidgetShopfront.Width * WidgetShopfront.Height * OffscreenTarget.BytesPerPixel];

        var frames = 0;
        while (_shopfront.Paint(_pixels).SpritesDrawn < 2 && ++frames < MostUploadFrames)
        {
        }

        Assert.That(frames, Is.LessThan(MostUploadFrames), "The packs' pictures never reached the GPU.");
    }

    [OneTimeTearDown]
    public void CloseThePacksTheShopfrontTheLogAndTheApp()
    {
        _shopfront.Dispose();
        _log.Dispose();
        _app.Dispose();
        foreach (var pack in _loaded)
        {
            pack.Dispose();
        }

        Directory.Delete(_packs, recursive: true);
    }

    [Test]
    public void Paint_WhereAModPackShipsASignAtTheBasePacksPath_DrawsTheModPacksSign()
    {
        _shopfront.Paint(_pixels);

        Assert.That(ColoursOf(left: 0), Is.All.EqualTo(ModPackSign));
    }

    [Test]
    public void Paint_WithAPictureOnlyTheModPackShips_DrawsItBesideTheSign()
    {
        _shopfront.Paint(_pixels);

        Assert.That(ColoursOf(WidgetShopfront.SignSide), Is.All.EqualTo(ModPackBanner));
    }

    // A mod sees what it drew the way the engine's own code does (goal.md *Visibility*).
    [Test]
    public void Paint_OnceBothPacksPicturesAreOnTheGpu_ReportsBothSpritesDrawn()
    {
        var report = _shopfront.Paint(_pixels);

        Assert.Multiple(() =>
        {
            Assert.That(report.SpritesDrawn, Is.EqualTo(2));
            Assert.That(report.SpritesSkipped, Is.Zero);
        });
    }

    // Where the mod's own IDs put their pictures in a pack, which is the renderer's rule, not this test's.
    private static string ArtPathOf(NamespacedId id) => $"art/{id.Pack}/{id.Name}.png";

    private ContentPack PackOf(string pack, params (string Path, Rgba Colour)[] pictures)
    {
        var root = Path.Combine(_packs, pack);
        foreach (var (path, colour) in pictures)
        {
            var file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var writing = File.Create(file);
            new PngEncoder().WriteRgba(
                writing, WidgetShopfront.SignSide, WidgetShopfront.SignSide, PictureOf(colour));
        }

        var opened = FolderPack.Open(pack, root);
        Assert.That(opened.Error, Is.Null, "the test's own pack has to open");
        return opened.Pack!;
    }

    private static byte[] PictureOf(Rgba colour)
    {
        var pixels = new byte[WidgetShopfront.SignSide * WidgetShopfront.SignSide * OffscreenTarget.BytesPerPixel];
        for (var at = 0; at < pixels.Length; at += OffscreenTarget.BytesPerPixel)
        {
            pixels[at] = colour.Red;
            pixels[at + 1] = colour.Green;
            pixels[at + 2] = colour.Blue;
            pixels[at + 3] = colour.Alpha;
        }

        return pixels;
    }

    // The colours of one of the shopfront's two squares, which starts at its top because the shopfront is one
    // row of squares.
    private IEnumerable<Rgba> ColoursOf(int left) =>
        from row in Enumerable.Range(0, WidgetShopfront.Height)
        from column in Enumerable.Range(left, WidgetShopfront.SignSide)
        let at = ((row * WidgetShopfront.Width) + column) * OffscreenTarget.BytesPerPixel
        select new Rgba(_pixels[at], _pixels[at + 1], _pixels[at + 2], _pixels[at + 3]);
}
