// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.RenderSmoke;

/// <summary>
/// The screen a controlled host check shows: a toolbar whose first button is bound to the one command this
/// run's world takes and whose second is turned off, a page with more in it than fits, a field to type in and
/// a table of goods to scroll and sort. It is a screen to be read and driven rather than looked at - a game's
/// own screens are the game's - so it is laid out every frame and served to whatever client is reading it,
/// and the glyphs its labels would need are never asked for (<see cref="FixedAdvanceFace"/>).
/// </summary>
internal sealed class CheckScreen : IDisposable
{
    /// <summary>The widget a client clicks to give this run's one command.</summary>
    public const string OrderButton = "buy";

    /// <summary>A button of the same toolbar that is turned off, which a click on is refused by name.</summary>
    public const string LockedButton = "locked";

    /// <summary>The page a client scrolls, which holds three times what it shows.</summary>
    public const string Page = "page";

    /// <summary>The field a client types into.</summary>
    public const string Field = "name";

    /// <summary>The table a client scrolls and sorts, which shows fewer rows than it holds.</summary>
    public const string Table = "goods";

    private const int PixelSize = 8;
    private const int RowHeight = 20;
    private const int ToolbarHeight = 24;
    private const int PageHeight = 40;
    private const int PageContentHeight = 120;
    private const int FieldHeight = 24;
    // The rows the table shows at once, under a header strip one row high, of the three it holds: a client
    // that scrolls or sorts it sees the order change and reads the rest by paging.
    private const int RowsOnShow = 2;

    private static readonly int[] ColumnWidths = [60, 40];
    private static readonly string[] Headers = ["name", "price"];

    private readonly FixedAdvanceFace _face = new();
    private readonly WidgetTree _tree = new();
    private readonly BoundValues<CheckScreenView> _bound;
    private readonly ScreenReads _reads = new();

    // The clock the screen's frames are timed by, which is what a hover rests against. A host check has no
    // clock of its own, so the frames carry the time since the screen was built.
    private readonly Stopwatch _since = Stopwatch.StartNew();

    private readonly CheckScreenView _view;

    /// <summary>Builds the screen over the host whose commands its bound button gives.</summary>
    /// <param name="commands">The host's own map of actions to commands, which a click submits through.</param>
    /// <param name="order">The action the bound button gives, which the host maps to this world's command.</param>
    /// <param name="width">How wide the screen is laid out, in pixels.</param>
    /// <param name="height">How tall it is laid out, in pixels.</param>
    public CheckScreen(ActionCommands commands, NamespacedId order, int width, int height)
    {
        _view = new CheckScreenView(commands, order);
        _bound = new BoundValues<CheckScreenView>(_view);
        // A widget's children are a run of the tree, so all of one parent's go in together: the four the
        // screen itself holds first, then the toolbar's two and the page's one.
        var toolbar = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = ToolbarHeight },
            id: "toolbar");
        var page = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = PageHeight },
            id: Page);
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.TextField),
            new WidgetLayout { Height = FieldHeight },
            new TextFieldWidget(_face, PixelSize),
            id: Field);
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = RowHeight * (RowsOnShow + 1) },
            new TableWidget(new CheckScreenRows(), ColumnWidths, RowHeight, _face, PixelSize, Headers),
            id: Table);
        var orderButton = _tree.Add(
            toolbar,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Grow = 1 },
            new ButtonWidget("buy", _face, PixelSize),
            id: OrderButton);
        _tree.Add(
            toolbar,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Grow = 1 },
            new ButtonWidget("locked", _face, PixelSize) { Enabled = false },
            id: LockedButton);
        _tree.Add(
            page, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = PageContentHeight }, id: "inside");
        _tree.LayOut(width, height);

        // After the layout, because binding a command reads the widget it is bound to.
        _bound.Gives(_tree, orderButton, nameof(CheckScreenView.Load), _view.Give);
    }

    /// <summary>What a client reads this screen through and drives it by.</summary>
    public ScreenReads Reads => _reads;

    /// <summary>How many clicks through the control API have given the bound command.</summary>
    public int CommandsGiven { get; private set; }

    /// <summary>When the frame being served is, on the clock this screen's frames are timed by.</summary>
    public long AtMilliseconds => (long)_since.Elapsed.TotalMilliseconds;

    /// <summary>
    /// Lays the screen out for this frame and serves whatever a client asked of it, which is the point of the
    /// frame where the screen stands still. Called by the thread that draws, once a frame.
    /// </summary>
    /// <param name="width">How wide the host's target is now, in pixels.</param>
    /// <param name="height">How tall it is now, in pixels.</param>
    /// <param name="frame">The number of this frame, which is what an answer taken here carries.</param>
    public void Serve(int width, int height, long frame)
    {
        _tree.LayOut(width, height);
        _reads.ServeTheFrame(_tree, frame);
    }

    /// <summary>
    /// Clicks <paramref name="id"/> and gives whatever command the widget the click landed on was bound to,
    /// which is the step a game's own frame takes with the widget reporting the pointer answered. A click
    /// that was refused reached no widget, so it gives nothing; a click that was not landed on exactly the
    /// widget named, because the pointer goes to the middle of what is visible of it and hit testing says
    /// which widget holds that point (<see cref="WidgetTree.Click"/>).
    /// </summary>
    public InputRefusal ClickAndGiveWhatIsBound(WidgetTree screen, string id, long atMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(screen);

        var refusal = screen.Click(id, atMilliseconds);
        if (refusal == InputRefusal.None && _bound.Clicked(screen, screen.WidgetOf(id)))
        {
            CommandsGiven++;
        }

        return refusal;
    }

    public void Dispose() => _reads.Dispose();
}
