// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.DevTools;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// Everything the scene does before its first measured frame: the tools' pack read, the views opened, the
/// tools opened on their own key with a line standing in their console, and the setup frames that fill the
/// glyph atlas and the console's transcript.
/// </summary>
internal sealed partial class DevToolsConsoleLoad
{
    private const char FirstPrintable = ' ';
    private const char LastPrintable = '~';

    private static readonly Rgba SeenByNobody = new(0, 0, 0, 0);

    // The most quads and glyphs one frame of this scene puts on the GPU: the table's own, and the tools' on
    // top of them.
    private static int SpritesAFrame(TableLoadSize size) =>
        DrawnTableLoad.SpritesFor(size) + MostToolsQuads + MostToolsGlyphs;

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

    // Every character the table and the tools can show, one glyph each. Sorted by name
    // the table shows one good's name alone, so the letters of the other first appear at a later sort, where
    // waiting for quiet frames never sees them: rasterizing those three read as 19 KB in some passes.
    private static LaidOutGlyph[] EveryCharacterOf(IFontFace face)
    {
        var glyphs = new LaidOutGlyph[LastPrintable - FirstPrintable + 1];
        for (var at = 0; at < glyphs.Length; at++)
        {
            glyphs[at] = new LaidOutGlyph(face.GlyphFor((char)(FirstPrintable + at)), 0, ToolsPixelSize);
        }

        return glyphs;
    }

    // Everything between a built host and the first frame a caller runs: the views opened, the tools
    // opened on the key their pack binds, the line typed into the console's entry, and setup frames enough to
    // fill the glyph atlas and the console's transcript.
    private void StartTheFrames(bool toolsOpen)
    {
        _host.InputStep = TakeTheFramesInput;
        _host.OpenView(TableViewId, DrawTheTable);
        _host.OpenView(ToolsViewId, DrawTheTools);
        if (toolsOpen)
        {
            OpenTheTools();
        }

        FillTheAtlasAndTheTranscript();
    }

    // Opens the tools on the key their own pack binds, and leaves the line this scene runs standing in their
    // console's entry.
    private void OpenTheTools()
    {
        ToolsOverAHost.OpenOnTheirOwnKey(_host, _screen, RunTick);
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
        _drawsEveryCharacter = true;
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

        _drawsEveryCharacter = false;
        _table.Restart();
        _frame = 0;
        _framesRun = 0;
        _glyphsAtTheStart = GlyphsCached;
        _linesRun = 0;
        _linesRefused = 0;
    }
}
