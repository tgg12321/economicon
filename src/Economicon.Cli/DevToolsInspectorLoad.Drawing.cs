// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Host;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// What the scene's two views draw: the table into the first and the tools' own tree over it in the second,
/// with the tools' refresh - where the three panels read whatever the run answered over the one state channel
/// - taken on the way (<see cref="DevToolsConsoleLoad"/> draws its two the same way).
/// </summary>
internal sealed partial class DevToolsInspectorLoad
{
    // The table's own view, drawn first: a pass takes one camera per frame and the first view that draws into
    // it gives it one, so the tools' view draws into the camera set here.
    private void DrawTheTable(ViewFrame frame)
    {
        var drawer = TheDrawerOf(frame);
        _text!.StartFrame();
        frame.Renderer.UseCamera(
            RenderPass.Ui, OrthographicCamera.OverPixels(_size.AreaWidth, _size.AreaHeight));
        _table.RunFrame(_frame);
        drawer.Draw(_table.DrawList, UiScale.One, Font);
    }

    // The tools' own view, opened after the table's so that their widgets land over its rows. Refreshing is
    // where the three panels read whatever the run answered over the one state channel and ask it for the
    // next thing they want.
    private void DrawTheTools(ViewFrame frame)
    {
        if (!_screen.IsOpen)
        {
            _toolsQuads = 0;
            _toolsGlyphs = 0;
            _plotsDrawn = 0;
            _plotPointsDrawn = 0;
            return;
        }

        var drawer = TheDrawerOf(frame);
        _ = _screen.Refresh(_host.Tick);
        CountAPageThatHasJustArrived();
        _toolsList.StartFrame(_screen.Tree.RectangleOf(WidgetTree.Root));
        _screen.Tree.WriteDrawList(_toolsList);
        drawer.Draw(_toolsList, UiScale.One, Font);
        _toolsQuads = _toolsList.Quads.Length;
        _toolsGlyphs = _toolsList.Glyphs.Length;
        _plotsDrawn = _toolsList.Polylines.Length;
        _plotPointsDrawn = _toolsList.LinePoints.Length;
    }

    // Whether the page line the inspector shows is another string from the one the frame before saw, which
    // is a page the run has just answered. Allocates nothing: the comparison is of references.
    private void CountAPageThatHasJustArrived()
    {
        var page = InspectorPageLine;
        if (ReferenceEquals(page, _pageOnShow))
        {
            return;
        }

        _pageOnShow = page;
        _pagesShown++;
    }

    // The one text drawer and interface drawer both views use, made on the first frame a renderer exists in
    // and kept from then on: a measured frame makes neither.
    private UiDrawer TheDrawerOf(ViewFrame frame)
    {
        _text ??= new TextDrawer(frame.Renderer, _glyphs);
        return _drawer ??= new UiDrawer(frame.Renderer, _text);
    }

    private void RunOneGlyphPass() => _text?.SendGlyphsToTheGpu();
}
