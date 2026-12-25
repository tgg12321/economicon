// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using Economicon.DevTools;
using Economicon.HotReload;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;

namespace SampleScene.Run;

/// <summary>
/// The sample's own wiring of the engine's presentation reload: a watch over every pack folder the run read
/// its content from, the read a settled save starts, and the tools' screen built again out of what that read
/// published. This is the whole of what a game's program writes to have the look, the wording and the screens
/// of a running game reload when a modder saves a file (work/m5-mod-dev-mode/goal.md, <i>Done when</i>,
/// "Screens, themes and text reload live").
/// </summary>
/// <remarks>
/// <para>
/// The watcher is the game's because <c>Economicon.HotReload</c> reaches the simulation, which no
/// presentation project of the engine may (progress.md, T2, the decision record). What the engine owns is
/// everything hard: coalescing a save burst, reading the packs off the frame thread, resolving the look and
/// putting it in use in one frame, and building the screen again with what its widgets were keeping.
/// </para>
/// <para>
/// <see cref="TakeWhateverWasSaved"/> runs on the thread that draws, once a frame, before the tools lay
/// themselves out: it reads no file itself, and allocates nothing on a frame with nothing saved.
/// </para>
/// </remarks>
internal sealed class PresentationReloadOverTheScene : IDisposable
{
    // How many frames the glyphs of a new look may be warmed over before it goes on screen anyway. The
    // tools' own atlas holds a screen of text, so a reload of their theme warms in a frame or two; this is
    // the bound a save of a style naming a font with far more coverage would be held to.
    private const int MostFramesAWarmingTakes = 120;

    // Read once and held: the tools' own property answers a fresh ID, and reading an ID from its text cuts
    // the pack and the name out of it, which a frame may not pay for (NamespacedId).
    private readonly NamespacedId _theme = ToolsScreen.Theme;

    private readonly PackWatch[] _watches;
    private readonly PresentationSwitch _switching;
    private readonly PresentationReload _reload;
    private readonly TextLibrary _texts;
    private readonly ToolsScreen _screen;
    private readonly IFontFace _face;
    private readonly int _pixelSize;

    private PresentationReloadOverTheScene(
        PackWatch[] watches,
        PresentationSwitch switching,
        PresentationReload reload,
        TextLibrary texts,
        ToolsScreen screen,
        IFontFace face,
        int pixelSize)
    {
        _watches = watches;
        _switching = switching;
        _reload = reload;
        _texts = texts;
        _screen = screen;
        _face = face;
        _pixelSize = pixelSize;
    }

    /// <summary>What the saves of this run came to, which is what a run reports with no window open.</summary>
    internal PresentationReload Reload => _reload;

    /// <summary>
    /// Watches every one of <paramref name="roots"/> and builds the reload that reads them again, into the
    /// same libraries the run's own load published into and against the same def types and rule values: a
    /// read made any other way would not read the same content.
    /// </summary>
    /// <param name="screen">The tools' screen, built again when a saved layout reaches it.</param>
    /// <param name="face">The font the tools are measured and drawn in, which a build again needs too.</param>
    /// <param name="pixelSize">How tall their text is drawn, in logical pixels.</param>
    /// <param name="roots">The pack folders the run read, which a save in any of them reloads.</param>
    /// <param name="loadOrder">The order the run opened those packs in, which a read keeps.</param>
    /// <param name="modules">The modules whose def types and rule values the packs are read with.</param>
    /// <param name="screens">The library the screens are published into, and read into again.</param>
    /// <param name="themes">The library the themes and styles are read into again.</param>
    /// <param name="texts">The library the languages and wordings are read into again.</param>
    /// <param name="fonts">The fonts registered, which a style naming a new font adds to.</param>
    /// <param name="glyphs">The supply a new look's glyphs are warmed through.</param>
    /// <param name="log">Where the switch writes what it put in use and what it refused.</param>
    internal static PresentationReloadOverTheScene Over(
        ToolsScreen screen,
        IFontFace face,
        int pixelSize,
        IReadOnlyList<string> roots,
        ImmutableArray<string> loadOrder,
        IModule[] modules,
        ScreenLibrary screens,
        ThemeLibrary themes,
        TextLibrary texts,
        FontLibrary fonts,
        GlyphSupply glyphs,
        JsonLinesLog log)
    {
        var watches = new PackWatch[roots.Count];
        for (var root = 0; root < roots.Count; root++)
        {
            watches[root] = PackWatch.Over(TheNameOf(roots[root]), roots[root], TimeProvider.System);
        }

        var switching = new PresentationSwitch(
            texts,
            fonts,
            glyphs,
            MostFramesAWarmingTakes,
            log.CreateLogger("engine:ui"),
            OnAThreadOfItsOwn);
        var reload = PresentationReload.Of(
            roots,
            loadOrder,
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            themes,
            texts,
            fonts,
            NoIconIsAsked,
            switching,
            screens.Load);
        return new PresentationReloadOverTheScene(
            watches, switching, reload, texts, screen, face, pixelSize);
    }

    /// <summary>
    /// Takes whatever the watches have settled, starts the read a save is waiting for, moves the switch
    /// along and puts on view the screen a finished read built again. The thread that draws calls this once
    /// a frame; a frame with nothing saved polls the watches and nothing else.
    /// </summary>
    internal void TakeWhateverWasSaved()
    {
        foreach (var watch in _watches)
        {
            while (watch.TryTakeEdit(out _))
            {
                _reload.SomethingWasSaved();
            }
        }

        _ = _reload.BeginWhatIsDue(_theme, _texts.Language, UiScale.One);

        // The frame the read's own look goes in use is the frame the screen is built again from: the build
        // reads the layouts that read published, and the tree it leaves is restyled with that look.
        if (_switching.Advance())
        {
            _ = _screen.BuildItAgain(_face, _pixelSize);
        }

        if (_reload.TakeWhatTheReadLeft())
        {
            _ = _screen.ShowWhatAReloadReported(_reload.TheLastFault);
        }

        _ = _screen.PutOnViewWhatWasBuiltAgain();
    }

    public void Dispose()
    {
        foreach (var watch in _watches)
        {
            watch.Dispose();
        }
    }

    // A read runs on a thread of its own: the thread that draws may read no file, and a pass of the sample's
    // loading thread is for the glyphs a frame is waiting on (SceneLoadingThread).
    private static void OnAThreadOfItsOwn(Action read) =>
        new Thread(() => read())
        {
            IsBackground = true,
            Name = "sample content reload",
        }.Start();

    // No style of the tools' packs names an icon, so nothing asks for one. A pack that gave one of their
    // styles an icon would be read this far and refused here, loudly, rather than drawn without it.
    private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
        throw new InvalidOperationException(
            $"No style the sample's development tools are drawn with names an icon, and '{icon}' was asked for.");

    // What a watch calls the folder it watches, which is what its messages name: the folder's own name, as
    // the engine's own reload driver names it (PackReloads).
    private static string TheNameOf(string folder) =>
        Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
}
