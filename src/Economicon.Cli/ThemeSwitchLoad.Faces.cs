// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Cli;

/// <content>
/// The check that the text on the screen was laid out in the font it was drawn in. A glyph is a number, and
/// two font files number their glyphs differently, so text laid out in another face draws other letters and
/// nothing else in a pass would show it.
/// </content>
internal sealed partial class ThemeSwitchLoad
{
    // Reads what the frame drew: the glyphs its draw list holds against the glyphs the font it was drawn in
    // has for the same characters. One row of cells a frame, so the check costs each frame the same few
    // lookups: the view scrolls a row a frame, so every row on the screen at a switch comes to the top. The
    // line is read in the frame a look is first drawn in, because reading its characters builds a string.
    // A table writes its runs column by column and every cell of this scene has text, so the topmost row's
    // cell in a column is that column's first run.
    private void CountAFrameInAnotherFace(bool restyled)
    {
        var runs = _load.DrawList.GlyphRuns;
        var sameFace = !restyled || IsDrawnBy(runs[^1], _lineText.Text);
        var cells = _table.Cells;
        for (var column = 0; column < TableLoad.Columns; column++)
        {
            sameFace &= IsDrawnBy(
                runs[column * _table.RowsLaidOut], _table.TextOf(cells[column]));
        }

        _framesInAnotherFace += sameFace ? 0 : 1;
    }

    // A space is drawn with no glyph at all, and every other character of the scene with one of its own.
    private bool IsDrawnBy(DrawGlyphRun run, ReadOnlySpan<char> text)
    {
        var glyphs = _load.DrawList.Glyphs.Slice(run.FirstGlyph, run.GlyphCount);
        var next = 0;
        foreach (var character in text)
        {
            if (character == ' ')
            {
                continue;
            }

            if (next == glyphs.Length || glyphs[next].Glyph != _face.GlyphFor(character))
            {
                return false;
            }

            next++;
        }

        return next == glyphs.Length;
    }
}
