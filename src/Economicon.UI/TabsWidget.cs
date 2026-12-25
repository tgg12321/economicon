// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:tabs</c> kind: the headers along the top of it, which tab is
/// chosen, and where the last layout put each header. The content of a tab is a child widget of the tabs
/// widget, one child per header in header order, and the screen lays out and draws the chosen tab's child
/// alone.
/// </summary>
/// <remarks>
/// The header strip is as high as the widget was built to make it and the tabs' content gets what it leaves,
/// which is why that height is the widget's and not a look: a layout runs before any colour or size of a
/// frame's looks reaches a widget.
/// </remarks>
public sealed class TabsWidget
{
    private readonly TextWidget[] _labels;
    private readonly LaidOutRect[] _headers;
    private int _chosen;
    private bool _stale = true;

    /// <summary>Tabs under these headers, the strip this high and each label this far inside its header.</summary>
    /// <param name="headers">The label of each tab's header, in tab order; at least one.</param>
    /// <param name="headerHeight">How high the header strip is in logical units.</param>
    /// <param name="headerPadding">How far a label sits from each side of its own header, in logical units.</param>
    /// <param name="face">The face every header's label is laid out in.</param>
    /// <param name="pixelSize">The pixel size those labels are laid out at.</param>
    /// <exception cref="ArgumentException">There is no header at all.</exception>
    public TabsWidget(
        ReadOnlySpan<string> headers, int headerHeight, int headerPadding, IFontFace face, int pixelSize)
    {
        if (headers.Length == 0)
        {
            throw new ArgumentException(
                "A tabs widget shows one tab under each of its headers, so it has at least one header.",
                nameof(headers));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(headerHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(headerPadding);

        _labels = new TextWidget[headers.Length];
        _headers = new LaidOutRect[headers.Length];
        for (var tab = 0; tab < headers.Length; tab++)
        {
            _labels[tab] = new TextWidget(headers[tab], face, pixelSize);
        }

        HeaderHeight = headerHeight;
        HeaderPadding = headerPadding;
        PixelSize = pixelSize;
    }

    /// <summary>How many tabs there are, which is how many children the widget holds.</summary>
    public int TabCount => _labels.Length;

    /// <summary>How high the header strip is in logical units.</summary>
    public int HeaderHeight { get; }

    /// <summary>How far a label sits from each side of its own header, in logical units.</summary>
    public int HeaderPadding { get; }

    /// <summary>
    /// The tab whose content is shown, counted from the first header. Presentation state: a click on a
    /// header chooses at once, and whatever the game does about it follows as a command.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such tab.</exception>
    public int Chosen
    {
        get => _chosen;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value, TabCount);
            if (value == _chosen)
            {
                return;
            }

            _chosen = value;
            _stale = true;
        }
    }

    /// <summary>The strip the headers were laid out across, which is the top of the widget's content box.</summary>
    public LaidOutRect HeaderStrip { get; private set; }

    /// <summary>
    /// Where the last layout put one tab's header. Headers are as wide as their own labels, so a strip too
    /// narrow for all of them leaves the last ones reaching past its right edge, where the frame clips them.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such tab.</exception>
    public LaidOutRect HeaderOf(int tab)
    {
        ThrowIfNotATab(tab);
        return _headers[tab];
    }

    /// <summary>Where a header's label is drawn from: inside its header, centred down the strip.</summary>
    public LaidOutRect LabelBoxOf(int tab)
    {
        ThrowIfNotATab(tab);
        var header = _headers[tab];
        var text = _labels[tab].LaidOut;
        return new LaidOutRect(
            header.X + HeaderPadding,
            header.Y + HalfOf(header.Height - text.Height),
            Math.Max(0, header.Width - (2 * HeaderPadding)),
            text.Height);
    }

    /// <summary>The pixel size the labels' glyphs were laid out at, which whoever draws them looks up by.</summary>
    internal int PixelSize { get; }

    /// <summary>The glyphs of one header's label, placed from the top left of <see cref="LabelBoxOf"/>.</summary>
    internal ReadOnlySpan<LaidOutGlyph> GlyphsOf(int tab) => _labels[tab].Glyphs;

    /// <summary>How many glyphs every header's label comes to, which is what a frame needs room for.</summary>
    internal int GlyphCount()
    {
        var glyphs = 0;
        foreach (var label in _labels)
        {
            glyphs += label.LaidOut.GlyphCount;
        }

        return glyphs;
    }

    /// <summary>
    /// Answers one navigation action while the strip holds the focus, and whether the strip took it: the
    /// sideways arrows choose the tab beside the chosen one and wrap round the strip, as the W3C's tab
    /// pattern has it, Home and End choose the first and the last, and the page keys choose the tab beside
    /// it too, as every browser's own tab strip does. A strip takes nothing else: up and down belong to
    /// whatever the chosen tab holds, which moving the focus on reaches.
    /// </summary>
    internal bool Navigate(NavigationAction action) => action switch
    {
        NavigationAction.MoveLeft or NavigationAction.MoveUpAPage => ChooseTheTabBeside(-1),
        NavigationAction.MoveRight or NavigationAction.MoveDownAPage => ChooseTheTabBeside(1),
        NavigationAction.MoveToTheFirst => ChooseTheTab(0),
        NavigationAction.MoveToTheLast => ChooseTheTab(TabCount - 1),
        _ => false,
    };

    private bool ChooseTheTabBeside(int tabs) => ChooseTheTab((Chosen + tabs + TabCount) % TabCount);

    private bool ChooseTheTab(int tab)
    {
        Chosen = tab;
        return true;
    }

    /// <summary>Whether the chosen tab or any header's label has moved since the last layout.</summary>
    internal bool MustLayOutAgain()
    {
        if (_stale)
        {
            return true;
        }

        foreach (var label in _labels)
        {
            if (label.Stale)
            {
                return true;
            }
        }

        return false;
    }

    internal void MakeEverythingStale()
    {
        _stale = true;
        foreach (var label in _labels)
        {
            label.MakeStale();
        }
    }

    /// <summary>
    /// Chooses the tab whose header is drawn at a point in the pixels of the last layout, and leaves the
    /// chosen tab alone when the point is on the strip beside every header. The headers are compared in
    /// pixels, so a click lands on the header whose pixels the pointer is really over.
    /// </summary>
    internal void ChooseTheHeaderAt(WidgetTree tree, int xInPixels, int yInPixels)
    {
        for (var tab = 0; tab < _headers.Length; tab++)
        {
            if (tree.PixelsOf(_headers[tab]).Contains(xInPixels, yInPixels))
            {
                Chosen = tab;
                return;
            }
        }
    }

    internal void WriteShownText(ShownText into)
    {
        foreach (var label in _labels)
        {
            label.WriteShownText(into, theStyleSizesIt: false);
        }
    }

    /// <summary>
    /// Lays every header out left to right across the strip, each as wide as its own label, in the face its
    /// screen is drawn in or in its own where there is none.
    /// </summary>
    internal void LayOut(LaidOutRect strip, IFontFace? face)
    {
        HeaderStrip = strip;
        var x = strip.X;
        for (var tab = 0; tab < _labels.Length; tab++)
        {
            _labels[tab].DrawAt(pixelSize: null, face);

            // A label wraps at the strip itself: nothing wider than the whole widget can read as one header.
            _labels[tab].LayOut(Math.Max(1, strip.Width - (2 * HeaderPadding)));
            var width = _labels[tab].LaidOut.Width + (2 * HeaderPadding);
            _headers[tab] = new LaidOutRect(x, strip.Y, width, strip.Height);
            x += width;
        }

        _stale = false;
    }

    // Rounded towards the top, so a label a unit short of its strip sits on the earlier unit either way.
    private static int HalfOf(int space) => space >= 0 ? space / 2 : (space - 1) / 2;

    private void ThrowIfNotATab(int tab)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tab);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(tab, TabCount);
    }
}
