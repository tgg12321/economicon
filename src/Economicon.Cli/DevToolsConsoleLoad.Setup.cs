// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// Everything the scene does before its first measured frame: the tools' pack read, the views opened, the
/// tools opened on their own key with a line standing in their console, and the setup frames that fill the
/// glyph atlas and the console's transcript.
/// </summary>
internal sealed partial class DevToolsConsoleLoad
{
    // The most quads and glyphs one frame of this scene puts on the GPU: the table's own, and the tools' on
    // top of them.
    private static int SpritesAFrame(TableLoadSize size) =>
        DrawnTableLoad.SpritesFor(size) + MostToolsQuads + MostToolsGlyphs;

    // The tools' pack, read the way a game reads it: the folder it travels in opened through PackSet, the
    // engine's presentation def types registered as a host registers them, the theme and screen libraries'
    // own stages attached to the load, and the key their pack binds read into the host's own bindings.
    private static ToolsScreen TheToolsOverTheTable(GameHost host)
    {
        var views = new ViewModelTypes();
        ToolsScreen.RegisterTheViewModel(views);
        var screens = new ScreenLibrary(new WidgetTypes(), views);
        var themes = new ThemeLibrary();
        using var packs = PackSet.Open([ToolsScreen.PackFolder]);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new PresentationDefsModule()),
            new RuleValueCatalogue([]),
            themes.Load,
            screens.Load,
            host.Bindings.Load);
        if (load.Errors.Length > 0)
        {
            throw new InvalidOperationException(
                $"The tools' pack under '{ToolsScreen.PackFolder}' did not load: {load.Errors[0].Message}");
        }

        return new ToolsScreen(
            screens, themes, new TimeControls(host), TheConsole(), NoTunableIsChanged, new StateQueries(host));
    }

    // This scene's console: one answer to whatever line it is given, written into the buffer the tools hand
    // it. What a line does belongs to the game whose registry it runs through (ConsoleRun); what a frame here
    // measures is the console's own work - the line read off the entry, run, and shown in the transcript - so
    // the answer is a line this type already holds and running one allocates nothing.
    private static ConsoleRun TheConsole() => (_, answer) => Written(TheAnswerToTheLine, answer);

    // No tunable is driven by this scene, and a game whose modules registered none answers exactly this way.
    private static int NoTunableIsChanged(ReadOnlySpan<char> tunable, ReadOnlySpan<char> value, Span<char> answer)
    {
        _ = tunable;
        _ = value;
        return Written("this scene registers no tunables.", answer);
    }

    // One answer written where the tools asked for it, cut to the room they gave.
    private static int Written(ReadOnlySpan<char> shown, Span<char> answer)
    {
        var written = shown[..Math.Min(shown.Length, answer.Length)];
        written.CopyTo(answer);
        return written.Length;
    }

    // Everything between a built host and the first frame a caller runs: the renderer's own rectangle texel
    // carried to the GPU, the views opened, the tools opened on the key their pack binds, the line typed into
    // the console's entry, and setup frames enough to fill the glyph atlas and the console's transcript.
    private void StartTheFrames(bool toolsOpen)
    {
        HostStart.CarryTheRectangleTexelToTheGpu(_host, _size.AreaWidth, _size.AreaHeight);
        _host.InputStep = TakeTheFramesInput;
        _host.OpenView(TableViewId, DrawTheTable);
        _host.OpenView(ToolsViewId, DrawTheTools);
        if (toolsOpen)
        {
            OpenTheTools();
        }

        FillTheAtlasAndTheTranscript();
    }

    // Opens the tools the way a developer does: the key their own pack binds, pressed and let go again, with a
    // frame for each. A press still standing when the measured frames begin would close them again.
    private void OpenTheTools()
    {
        if (!_host.Bindings.TryKey(DevelopmentTools.OpenAction, out var key))
        {
            throw new InvalidOperationException(
                "The tools' pack was loaded without the key they open on reaching the host's bindings.");
        }

        _host.Injection.PressKey(key);
        RunTick();
        _host.Injection.ReleaseKey(key);
        RunTick();
        if (!_screen.IsOpen)
        {
            throw new InvalidOperationException("The tools did not open on the key their pack binds.");
        }

        if (_screen.Tree.TypeInto(ConsoleEntry, TheLineItRuns) != InputRefusal.None)
        {
            throw new InvalidOperationException(
                $"The line '{TheLineItRuns}' could not be typed into the tools' console.");
        }
    }

    // Every character the table and the tools draw reaches the atlas and the GPU, and the console's transcript
    // fills, before the first frame a caller runs, so no measured frame rasterizes, uploads or allocates for
    // something it has not seen. The frames this takes are the scene's own and are forgotten afterwards.
    private void FillTheAtlasAndTheTranscript()
    {
        var quiet = 0;
        var frames = 0;
        while (quiet < QuietFramesThatFillTheAtlas || frames < FramesThatFillTheTranscript)
        {
            if (frames >= MostSetupFrames)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"The scene's glyphs were still arriving after {frames} frames of warm-up."));
            }

            var cached = _text?.Report.Atlas.GlyphsCached ?? 0;
            BeforeTick();
            RunTick();
            _work.WaitForThePassAskedFor();
            var settled = _text is { Report: var text }
                && text.Atlas.GlyphsCached == cached
                && text.GlyphsPending == 0
                && text.PagesWaitingForTheGpu == 0;
            quiet = settled ? quiet + 1 : 0;
            frames++;
        }

        _table.Restart();
        _frame = 0;
        _framesRun = 0;
        _linesRun = 0;
        _linesRefused = 0;
    }
}
