// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// What the text scene draws into: the window-less app, the renderer, the offscreen target, the fonts and the
/// drawer, made together before the first frame and released together after the last.
/// </summary>
public sealed partial class TextLoad
{
    // Everything the scene draws with, made together and released together.
    private readonly record struct TextScene(
        App App,
        JsonLinesLog Log,
        Renderer Renderer,
        OffscreenTarget Target,
        FontLibrary Fonts,
        TextDrawer Drawer);

    // SDL is process-wide and a half-built scene would hold it for good, so whatever was made before a
    // failure is released here rather than waiting for a caller that has no object to dispose.
    private static TextScene BuildTheScene(
        int width, int height, bool refilling, ReadOnlyMemory<byte> fontFile)
    {
        var app = new App();
        JsonLinesLog? log = null;
        Renderer? renderer = null;
        OffscreenTarget? target = null;
        TextDrawer? drawer = null;
        try
        {
            log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            var logger = log.CreateLogger("text-load");
            renderer = new Renderer(app, new RendererSettings(
                RendererSettings.DefaultFramesInFlight,
                Glyphs,
                RendererSettings.DefaultUploadBytesPerFrame), log);
            target = renderer.CreateOffscreenTarget(width, height);

            var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
            fonts.Register(BodyFontId, fontFile);

            // The refilling run registers its heading font while frames draw; the cached run has both from
            // the start, so its first measured frame draws every glyph of the scene.
            if (!refilling)
            {
                fonts.Register(HeadingFontId, fontFile);
            }

            var pageSize = refilling ? RefillingPageSize : CachedPageSize;
            var supply = new GlyphSupply(
                new GlyphAtlas(pageSize, pageCount: 1, Padding), fonts, PixelBudgetPerFrame, logger);
            drawer = new TextDrawer(renderer, supply);
            return new TextScene(app, log, renderer, target, fonts, drawer);
        }
        catch
        {
            Release(app, log, renderer, target, drawer);
            throw;
        }
    }

    // In the reverse of the order they were made, and tolerant of what a half-built scene left unmade: the
    // pages and the target belong to the renderer's device, which belongs to the App.
    private static void Release(
        App app, JsonLinesLog? log, Renderer? renderer, OffscreenTarget? target, TextDrawer? drawer)
    {
        drawer?.Dispose();
        target?.Dispose();
        renderer?.Dispose();
        log?.Dispose();
        app.Dispose();
    }

    private static void ThrowIfTheSceneCannotBeDrawn(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
    }

    // The font the scene draws in: a real TrueType file, because a stand-in whose glyphs are boxes rasterizes
    // in a fraction of the time and would understate the budget (progress.md, T10).
    private static byte[] ReadTheFontFile() =>
        File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "fonts", "syncopate", "Syncopate-Regular.ttf"));
}
