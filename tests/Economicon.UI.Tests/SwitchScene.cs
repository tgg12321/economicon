// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.UI.Tests;

/// <summary>
/// A running interface the look and the wording of which can be switched: one pack holding both a theme's
/// styles and a language's wordings, loaded through the one content load a game runs, the fonts those styles
/// name registered and read, and a glyph supply over an atlas the test sizes. Frames are driven by hand
/// (<see cref="Frame"/>), and the load of a switch runs on a thread the test can wait for.
/// </summary>
internal sealed class SwitchScene : IDisposable
{
    /// <summary>The pack these scenes write, which every ID below belongs to.</summary>
    internal const string Pack = "testpack.themes";

    /// <summary>A second pack loaded beside it, for a test that needs two packs styling one slot.</summary>
    internal const string ModPack = "testpack.themes-mod";

    internal const string Plain = "testpack.themes:plain";
    internal const string Dark = "testpack.themes:dark";
    internal const string Body = "testpack.themes:body";
    internal const string Display = "testpack.themes:display";

    private const int Padding = 1;
    private const int PixelBudget = 64 * 1024;

    private readonly TestFolder _folder;
    private readonly JsonLinesLog _log;
    private readonly FontFiles _files = new();
    private ThreadOfItsOwn? _background;
    private int _loadRanOn;

    /// <summary>Writes the pack, loads it, reads the fonts and opens the supply.</summary>
    /// <param name="themeDefs">The theme and style defs, as a pack writes them.</param>
    /// <param name="textDefs">The language and wording defs, as a pack writes them.</param>
    /// <param name="fonts">
    /// The fonts the styles name, by ID, in the order they are numbered. A face of null is a file the reader
    /// refuses, which is a font a style names and nothing can draw with.
    /// </param>
    /// <param name="lines">Where the log's lines go, or null to keep none.</param>
    /// <param name="pageSize">How wide one atlas page is, which is how much the warming has room for.</param>
    /// <param name="mostFramesAWarmingTakes">The bound the switch goes ahead at.</param>
    /// <param name="screenDefs">
    /// The screen and widget defs of a layout file written beside them, or null for a scene with no screen:
    /// what a reload of a layout is read out of again.
    /// </param>
    /// <param name="modThemeDefs">
    /// A second pack's theme and style defs, loaded beside the first, or null for no second pack. The player
    /// order these two are opened under puts it <em>first</em>, so the first pack's styles are the ones that
    /// win: a load that fell back to ordering by ID would let this one win instead.
    /// </param>
    internal SwitchScene(
        string themeDefs,
        string textDefs,
        (string Id, IFontFace? Face)[] fonts,
        Stream? lines = null,
        int pageSize = 256,
        int mostFramesAWarmingTakes = 60,
        string? screenDefs = null,
        string? modThemeDefs = null)
    {
        ArgumentNullException.ThrowIfNull(fonts);

        _folder = TestFolder.Create();
        _log = new JsonLinesLog(lines ?? Stream.Null, world: 1, LogLevel.Information);
        PackFolder = screenDefs is null
            ? TestPacks.PackAt(
                _folder, Pack, null, ("defs/themes.json", themeDefs), ("defs/texts.json", textDefs))
            : TestPacks.PackAt(
                _folder,
                Pack,
                null,
                ("defs/themes.json", themeDefs),
                ("defs/texts.json", textDefs),
                ("defs/screens.json", screenDefs));
        Folders = modThemeDefs is null
            ? [PackFolder]
            : [PackFolder, TestPacks.PackAt(_folder, ModPack, null, ("defs/themes.json", modThemeDefs))];
        PlayerOrder = modThemeDefs is null ? [] : [ModPack, Pack];
        Packs = PackSet.Open(Folders, playerOrder: PlayerOrder);
        Themes = new ThemeLibrary();
        Texts = new TextLibrary(_log.CreateLogger("engine:text"));
        Screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        DefTypes = ModuleDefTypes.Of(new ThemeModule(), new ScreenModule());
        Values = new RuleValueCatalogue([]);
        Load = ContentLoad.Of(Packs, DefTypes, Values, Themes.Load, Texts.Load, Screens.Load);
        Fonts = new FontLibrary(_files.Read, BoxFonts.LargestFontBytes, _log.CreateLogger("engine:text"));
        foreach (var (id, face) in fonts)
        {
            Fonts.Register(new NamespacedId(id), face is null ? FontFiles.Damaged : _files.Of(face));
        }

        new ThreadOfItsOwn(() => Fonts.Load()).Join();
        Atlas = new GlyphAtlas(pageSize, pageCount: 1, Padding);
        Glyphs = new GlyphSupply(Atlas, Fonts, PixelBudget, _log.CreateLogger("engine:text"));
        Content = new PresentationContent(Themes, Fonts, Packs.Lookup, NoIconIsAsked);
        Switching = new PresentationSwitch(
            Texts,
            Fonts,
            Glyphs,
            mostFramesAWarmingTakes,
            _log.CreateLogger("engine:ui"),
            work => _background = new ThreadOfItsOwn(
                () =>
                {
                    Volatile.Write(ref _loadRanOn, Environment.CurrentManagedThreadId);
                    work();
                }));
    }

    /// <summary>Where this scene's pack was written, which is the folder a reload reads again.</summary>
    internal string PackFolder { get; }

    /// <summary>Every pack folder of this scene, as the load was given them.</summary>
    internal ImmutableArray<string> Folders { get; }

    /// <summary>The order the packs were opened under, which a reload must be given too.</summary>
    internal ImmutableArray<string> PlayerOrder { get; }

    internal PackSet Packs { get; }

    /// <summary>The def types the pack is read against, which a reload reads it against again.</summary>
    internal DefTypeRegistry DefTypes { get; }

    /// <summary>The rule values the pack's rules may name, which a reload hands the same load.</summary>
    internal RuleValueCatalogue Values { get; }

    internal ContentLoad Load { get; }

    /// <summary>The library the screens and widgets are read into, and read into again by a reload.</summary>
    internal ScreenLibrary Screens { get; }

    internal ThemeLibrary Themes { get; }

    internal TextLibrary Texts { get; }

    internal FontLibrary Fonts { get; }

    internal GlyphAtlas Atlas { get; }

    internal GlyphSupply Glyphs { get; }

    internal PresentationContent Content { get; }

    internal PresentationSwitch Switching { get; }

    /// <summary>The font files of this scene, for a test that holds a read or registers a font of its own.</summary>
    internal FontFiles Files => _files;

    /// <summary>
    /// The thread the last switch's load ran on, which is the thread this scene hands the work to and never
    /// the one drawing the frames.
    /// </summary>
    internal int ThreadTheLoadRanOn => Volatile.Read(ref _loadRanOn);

    /// <summary>The log everything here writes to, for a test that reads its lines back.</summary>
    internal JsonLinesLog Log => _log;

    /// <summary>
    /// A reload of this scene's own pack folder, reading into the libraries the frames draw from: what a
    /// game in mod-development mode holds while a modder edits the pack it loaded.
    /// </summary>
    internal PresentationReload Reloading() => PresentationReload.Of(
        Folders, PlayerOrder, DefTypes, Values, Themes, Texts, Fonts, NoIconIsAsked, Switching, Screens.Load);

    /// <summary>Writes a def file of the pack again, which is what a modder's editor does on save.</summary>
    internal void Save(string relativePath, string text) => _folder.Write($"{Pack}/{relativePath}", text);

    /// <summary>Waits for the load of the switch under way to finish on its own thread.</summary>
    internal void WaitForTheLoad()
    {
        _background?.Join();
        _background = null;
    }

    /// <summary>
    /// One frame, in the order a host runs it: open the frame, draw (which asks for the glyphs drawn), move
    /// the switch along, and rasterize what this frame's budget allows on a thread of its own. Answers
    /// whether the switch put a new set in use in this frame.
    /// </summary>
    internal bool Frame(Action? draw = null)
    {
        Glyphs.StartFrame();
        draw?.Invoke();
        var switched = Switching.Advance();
        new ThreadOfItsOwn(() => Glyphs.Rasterize()).Join();
        return switched;
    }

    /// <summary>
    /// Asks for the glyphs of <paramref name="text"/> as a widget drawing it would, and answers how many of
    /// them the atlas holds. Called inside a <see cref="Frame"/>'s draw.
    /// </summary>
    internal int Drawn(int font, int pixelSize, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        Fonts.TryFace(font, out var face);
        var there = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (face is not null && Glyphs.TryGet(font, pixelSize, face.GlyphFor(rune.Value), out _))
            {
                there++;
            }
        }

        return there;
    }

    /// <summary>Drives frames until the switch puts a new set in use, and answers how many it took.</summary>
    internal int FramesUntilItSwitches(int mostFrames, Action? draw = null)
    {
        for (var frame = 1; frame <= mostFrames; frame++)
        {
            if (Frame(draw))
            {
                return frame;
            }
        }

        return 0;
    }

    public void Dispose()
    {
        _background?.Join();
        Packs.Dispose();
        _log.Dispose();
        _folder.Dispose();
    }

    // No theme of these scenes names an icon, so being asked for one is the mistake a test would want to see.
    private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
        throw new InvalidOperationException($"No texture should have been asked for, and '{icon}' was.");
}
