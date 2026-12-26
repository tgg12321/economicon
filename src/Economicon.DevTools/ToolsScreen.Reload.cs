// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.UI;

namespace Economicon.DevTools;

/// <content>What a reload of the packs does to the tools: their screen built again, and what was refused.</content>
public sealed partial class ToolsScreen
{
    /// <summary>
    /// Starts building the tools' screen again out of the layout files their pack was read into again, off the
    /// frame thread, and answers whether it started one. A game in mod-development mode calls this on the frame
    /// a read of its packs went into use. Nothing is started while the tools are closed, while a build is under
    /// way, or when the read left no screen of theirs to build - a layout that took it away leaves what is on
    /// view on view.
    /// </summary>
    /// <param name="face">The font the tools are measured and drawn in.</param>
    /// <param name="pixelSize">That font's size, in logical pixels.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    public bool BuildItAgain(IFontFace face, int pixelSize) =>
        this.IsOpen && _reload.Begin(this.Tree, face, pixelSize);

    /// <summary>
    /// Puts the tools' screen built again on view and answers whether this frame did. From then on
    /// <see cref="Tree"/> is the tree built again, in the theme their pack gives them, with the focus, the
    /// scroll positions and the typed lines of the widgets the edit left alone put back into it. Allocates
    /// nothing on a frame with nothing waiting.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The layout read again names another view model than the tools', or no pack declares their theme any
    /// more.
    /// </exception>
    public bool PutOnViewWhatWasBuiltAgain()
    {
        if (!_reload.IsWaitingToGoOnView)
        {
            return false;
        }

        // A new one for each screen built, because one keeps every widget ever bound through it (BoundValues).
        _bound = new BoundValues<ToolsView>(_view);
        this.Tree = _reload.PutOnViewWhatWasBuilt(this.Bindings())!;
        this.ReadTheKindsOffTheTree();
        this.Tree.Restyle(_themes.Resolve(Theme));

        // The plots draw into the charts of the tree on view, and those of the tree before it are gone.
        _view.ForgetThePlotsCharts();
        this.TheChartsThePlotsDrawInto();
        return true;
    }

    /// <summary>
    /// Shows what a reload of the packs was refused for - its pack, file and line - or clears the message
    /// where <paramref name="fault"/> is null, which is what a reload that reached the screen leaves behind
    /// (<c>PresentationReload.TheLastFault</c>). Answers whether the message changed. A game calls it on the
    /// frames the reload says it moved; told the fault it is already showing, it writes nothing and allocates
    /// nothing.
    /// </summary>
    public bool ShowWhatAReloadReported(ContentError? fault)
    {
        if (fault == _showing)
        {
            return false;
        }

        _showing = fault;

        // The one string a mistake costs, which is paid once per mistake and not once per frame: the whole
        // line is what the pack, the file, the line and the reason read as (ContentError.ToString).
        _view.Fault = fault?.ToString() ?? string.Empty;
        return true;
    }

    /// <summary>
    /// Shows why the world is still running on the content it had, as a reload of the packs' defs that never
    /// came into use put it (<c>PackReloads.WhyTheWorldKeptItsContent</c>), or clears the message where
    /// <paramref name="reason"/> is null, which is what a reload the world took leaves behind. Answers
    /// whether the message changed. A game tells it every frame: told the reason it is already showing, it
    /// writes nothing and allocates nothing.
    /// </summary>
    public bool ShowWhyTheWorldKeptItsContent(string? reason)
    {
        var shown = reason ?? string.Empty;
        if (string.Equals(shown, _view.Kept, StringComparison.Ordinal))
        {
            return false;
        }

        _view.Kept = shown;
        return true;
    }
}
