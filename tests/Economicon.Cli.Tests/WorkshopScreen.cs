// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.DrivenHost;
using Economicon.Platform;
using Economicon.UI;
using TestMod;
using TestMod.Presentation;

namespace Economicon.Cli.Tests;

/// <summary>
/// The screen a served world is handed in these tests: a toolbar whose first button is bound to the stand-in
/// mod's dispatch command and whose second is turned off, a page holding three times what it shows, a field
/// to type in, a table of goods showing two of three under a header, and the mod's own widget kind beside
/// them. It is a screen to be read and driven rather than looked at, so it is laid out and served and its
/// labels never ask for a glyph (<see cref="FixedAdvanceFace"/>).
/// </summary>
internal sealed class WorkshopScreen : IDisposable
{
    /// <summary>The widget a client clicks to give the mod's dispatch command.</summary>
    public const string DispatchButton = "dispatch";

    /// <summary>A button of the same toolbar that is turned off, which a click on is refused by name.</summary>
    public const string LockedButton = "locked";

    /// <summary>The page a client scrolls, which holds three times what it shows.</summary>
    public const string Page = "page";

    /// <summary>The field a client types into.</summary>
    public const string Field = "name";

    /// <summary>The table a client scrolls and sorts, which shows fewer rows than it holds.</summary>
    public const string Table = "goods";

    /// <summary>The mod's own widget kind on the screen, whose state fields are the mod's own.</summary>
    public const string Bar = "warmth";

    /// <summary>Which lane the bound button sends crates down, which the mod's own system never fills.</summary>
    public const int Lane = 1;

    /// <summary>How many crates one click sends, which no tick of the mod's own system could have sent.</summary>
    public const long Crates = 2;

    /// <summary>The warmth the bar is full at, which the mod hands the widget rather than the widget holding it.</summary>
    public const long Warmest = 100;

    private const int PixelSize = 8;
    private const int Width = 160;
    private const int Height = 200;
    private const int RowHeight = 20;
    private const int ToolbarHeight = 24;
    private const int PageHeight = 40;
    private const int PageContentHeight = 120;
    private const int FieldHeight = 24;
    private const int BarHeight = 16;
    private const int RowsOnShow = 2;

    private static readonly int[] ColumnWidths = [60, 40];
    private static readonly string[] Headers = ["name", "price"];

    private readonly FixedAdvanceFace _face = new();
    private readonly WidgetTree _tree = new(WarmthBarType.RegisteredBesideTheEngineKinds());
    private readonly BoundValues<WorkshopScreenView> _bound;
    private readonly ScreenReads _reads = new();

    // The clock this screen's frames are timed by, which is what a hover rests against. A serve has no clock
    // of its own for a screen - the one it was handed is the world's, and a test holds that still - so the
    // frames carry the time since the screen was opened, as a windowed check's do.
    private readonly Stopwatch _since = Stopwatch.StartNew();

    private readonly WorkshopScreenView _view;

    /// <summary>
    /// Builds the screen over the serve's own map of actions to commands, which is what a click on the bound
    /// button submits through. Built inside <see cref="OpenScreen"/>, because the commands are the serve's.
    /// </summary>
    public WorkshopScreen(ActionCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);

        // The action the bound button gives, mapped to the mod's command before the screen binds anything to
        // it: a click submits through the same map a key bound to that action would.
        commands.Add(
            DispatchModule.Dispatch,
            DispatchModule.Dispatch,
            static payload => Dispatch.Write(payload, new Dispatch(Lane, Crates)));
        _view = new WorkshopScreenView(commands, DispatchModule.Dispatch);
        _bound = new BoundValues<WorkshopScreenView>(_view);

        // A widget's children are a run of the tree, so all of one parent's go in together: the five the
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
            new TableWidget(new WorkshopRows(), ColumnWidths, RowHeight, _face, PixelSize, Headers),
            id: Table);
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WarmthBarType.Kind),
            new WidgetLayout { Height = BarHeight },
            new WarmthBar(_face, PixelSize, Warmest),
            id: Bar);
        var dispatchButton = _tree.Add(
            toolbar,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Grow = 1 },
            new ButtonWidget("send", _face, PixelSize),
            id: DispatchButton);
        _tree.Add(
            toolbar,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Grow = 1 },
            new ButtonWidget("locked", _face, PixelSize) { Enabled = false },
            id: LockedButton);
        _tree.Add(
            page, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = PageContentHeight }, id: "inside");
        _tree.LayOut(Width, Height);

        // After the layout, because binding a command reads the widget it is bound to.
        _bound.Gives(_tree, dispatchButton, nameof(WorkshopScreenView.Dispatch), _view.Give);
    }

    /// <summary>How many clicks through the control API have given the mod's bound command.</summary>
    public int CommandsGiven { get; private set; }

    public void Dispose() => _reads.Dispose();

    /// <summary>What the serve drives this screen through.</summary>
    public DrivenScreen ForAServe() =>
        new(_reads, Serve, () => (long)_since.Elapsed.TotalMilliseconds, ClickAndGiveWhatIsBound);

    // Lays the screen out for this frame and serves whatever a client asked of it, which is the point of the
    // frame where the screen stands still.
    private void Serve(long frame)
    {
        _tree.LayOut(Width, Height);
        _reads.ServeTheFrame(_tree, frame);
    }

    // Clicks one widget and gives whatever command the widget the click landed on was bound to, which is the
    // step a game's own frame takes with the widget reporting the pointer answered.
    private InputRefusal ClickAndGiveWhatIsBound(WidgetTree screen, string id, long atMilliseconds)
    {
        var refusal = screen.Click(id, atMilliseconds);
        if (refusal == InputRefusal.None && _bound.Clicked(screen, screen.WidgetOf(id)))
        {
            CommandsGiven++;
        }

        return refusal;
    }
}
