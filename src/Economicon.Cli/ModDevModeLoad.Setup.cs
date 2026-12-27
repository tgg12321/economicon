// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <content>
/// Everything the scene composes before its first measured frame: the mode's own switch read, the pack read
/// through the ordinary content path, the screen opened and bound, the engine's reload wired over the pack's
/// folder, and the setup frames that fill the glyph atlas.
/// </content>
internal sealed partial class ModDevModeLoad
{
    // The mode as a game switches it: declared over a settings registry of the scene's own, off until
    // something turns it on, and read once here where a game's program composes its host.
    private static bool TheModeIsOn(bool turnItOn)
    {
        var mode = new ModDevelopmentMode(new PlayerSettings());
        if (turnItOn)
        {
            _ = mode.TurnOn();
        }

        return mode.IsOn;
    }

    // The reload's own work runs on a thread of its own: the thread that draws may read no file, and a pass
    // of the scene's glyph thread is for the glyphs a frame is waiting on (PresentationReloadOverTheScene).
    private void OnAThreadOfItsOwn(Action work) =>
        new Thread(() => OnTheReloadsOwnThread(work))
        {
            IsBackground = true,
            Name = "econ bench mod-dev reload",
        }.Start();

    // No style of this pack names an icon, so nothing asks for one. A pack that gave one of its styles an
    // icon would be read this far and refused here, loudly, rather than drawn without it.
    private static ArtTexture NoIconIsNamed(NamespacedId icon) =>
        throw new InvalidOperationException(
            $"No style of the mod-dev-mode pack names an icon, and '{icon}' was asked for.");

    // The pack's first load, through the calls a game's own content goes through: the themes, the wordings
    // and the screens read into the same libraries a reload reads them into again.
    private void ReadThePack()
    {
        var load = ContentLoad.Of(
            _packs,
            ModuleDefTypes.Of(new PresentationDefsModule()),
            new RuleValueCatalogue([]),
            _themes.Load,
            _texts.Load,
            _screens.Load);
        if (load.Errors.Length > 0)
        {
            throw new InvalidOperationException(
                $"The mod-dev-mode pack under '{this.PackFolder}' did not load: {load.Errors[0].Message}");
        }
    }

    // The engine's own switch of a game's look and wording, which a read of the packs runs as its load.
    private PresentationSwitch TheSwitch(JsonLinesLogger logger) =>
        new(_texts, _scene.Fonts, _scene.Glyphs, MostFramesAWarmingTakes, logger, OnAThreadOfItsOwn);

    // The reload over the same folder, def types and rule values the first load used, reading into the same
    // libraries: a read made any other way would not read the same content (PresentationReload.Of).
    private PresentationReload TheReload(PresentationSwitch switching) =>
        PresentationReload.Of(
            [this.PackFolder],
            [],
            ModuleDefTypes.Of(new PresentationDefsModule()),
            new RuleValueCatalogue([]),
            _themes,
            _texts,
            _scene.Fonts,
            NoIconIsNamed,
            switching,
            _screens.Load);

    // The library the screen is published into and read into again, holding the one view model this scene's
    // layout file names.
    private ScreenLibrary TheScreens()
    {
        var views = new ViewModelTypes();
        views.Register(new NamespacedId(ModDevModeView.Id), _viewType);
        return new ScreenLibrary(new WidgetTypes(), views);
    }

    // The screen as the pass's first frames draw it: built and bound in one call, which is what a game does
    // for a screen it opens before it starts drawing, and restyled in the look its own pack declares.
    private void OpenTheScreen()
    {
        _bound = new BoundValues<ModDevModeView>(_view);
        _bindings = TheBindings();
        _tree = new WidgetTree(_screens.Types);
        _screens.Open(_tree, _screen, _scene.Face, PixelSize, _bindings);
        _tree.Restyle(_themes.Resolve(_theme));
    }

    private ScreenBindings TheBindings() =>
        ScreenBindings.Of(_viewType, _bound, text: _view.Text, texts: _texts);

    // Every character the screen shows reaches the atlas and the GPU before the first frame a caller runs, so
    // no measured frame rasterizes, uploads or allocates for something it has not seen. The frames this takes
    // are the scene's own and are forgotten afterwards.
    private void FillTheAtlas()
    {
        var quiet = 0;
        while (quiet < QuietFramesThatFillTheAtlas)
        {
            if (_frame >= MostSetupFrames)
            {
                throw new InvalidOperationException(FormattableString.Invariant(
                    $"The mod-dev-mode scene's glyphs were still arriving after {_frame} frames."));
            }

            var cached = _scene.LastText.Atlas.GlyphsCached;
            BeforeTick();
            RunTick();
            _scene.FillTheAtlas(_list, UiScale.One, UiScene.Font);
            quiet = _scene.LastText.Atlas.GlyphsCached == cached ? quiet + 1 : 0;
        }

        _frame = 0;
        ForgetTheSetupFrames();
    }

    private void WaitForTheRead()
    {
        if (_switching is not null
            && !SpinWait.SpinUntil(() => _switching.State != SwitchState.Loading, LongestRead))
        {
            throw new InvalidOperationException("A read of the mod-dev-mode pack never finished.");
        }
    }
}
