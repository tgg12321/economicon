// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// One screen as an agent reads it: every widget's ID, kind, text, where it sits and what state it is in,
/// taken from the tree at one point of the frame and answered from itself afterwards. Nothing here points
/// back at a widget, so the frame may clear and rebuild the screen while this copy is being written out.
///
/// <para>
/// A copy is reused: <see cref="Take"/> writes over what the last one held and allocates nothing once the
/// buffers are big enough, so a host may take one every frame.
/// </para>
/// </summary>
public sealed class ScreenCopy
{
    /// <summary>How many widgets a copy holds when the caller asks for no limit of its own.</summary>
    public const int DefaultLimit = 200;

    /// <summary>
    /// The most widgets one copy holds. Past the largest screen the repo builds, so that an agent can read
    /// any of them in one answer and still has to page a screen beyond them.
    /// </summary>
    public const int LargestLimit = 2_000;

    private CopiedWidget[] _widgets = new CopiedWidget[DefaultLimit];
    private char[] _text = new char[4 * DefaultLimit];
    private int _written;

    /// <summary>The frame this copy was taken at, which is what an agent's next answer is compared against.</summary>
    public long Frame { get; private set; }

    /// <summary>How many widgets the whole screen held, however few of them this copy holds.</summary>
    public int Total { get; private set; }

    /// <summary>The widget of the screen this copy starts at.</summary>
    public int From { get; private set; }

    /// <summary>The most widgets this copy was allowed to hold.</summary>
    public int Limit { get; private set; }

    /// <summary>How many widgets this copy holds, which is at most <see cref="Limit"/>.</summary>
    public int Count { get; private set; }

    /// <summary>
    /// The widget the next copy of this screen should start at, or none when this copy reached the last one.
    /// What every other bounded answer of this engine reports its next page by.
    /// </summary>
    public int? Next => From + Count < Total ? From + Count : null;

    /// <summary>
    /// Takes the screen <paramref name="tree"/> shows as it stands, at the frame numbered
    /// <paramref name="frame"/>. The widgets are taken in the tree's own order, a parent before its children.
    /// </summary>
    /// <param name="tree">The screen to copy, which must have been laid out.</param>
    /// <param name="frame">The frame this copy is taken at.</param>
    /// <param name="from">
    /// The widget of the screen to start at. One past the last widget gives an empty copy with the screen's
    /// total, which is how a caller that paged too far finds out.
    /// </param>
    /// <param name="limit">How many widgets this copy may hold, between 1 and <see cref="LargestLimit"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="frame"/> or <paramref name="from"/> is below zero, or <paramref name="limit"/> is
    /// outside 1 to <see cref="LargestLimit"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException"><paramref name="tree"/> has not been laid out.</exception>
    public void Take(WidgetTree tree, long frame, int from = 0, int limit = DefaultLimit)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ThrowIfNotALimit(limit);

        var count = Math.Clamp(tree.Count - from, 0, limit);
        if (_widgets.Length < count)
        {
            Array.Resize(ref _widgets, Math.Max(count, _widgets.Length * 2));
        }

        // Nothing is answered from until every widget is in, so a copy the screen refused halfway through -
        // it has not been laid out, so it has no pixels - holds nothing rather than half a screen.
        Count = 0;
        _written = 0;
        From = from;
        var focused = tree.Focused;
        for (var at = 0; at < count; at++)
        {
            Copy(tree, from + at, at, focused);
        }

        Frame = frame;
        Total = tree.Count;
        Limit = limit;
        Count = count;
    }

    /// <summary>The ID the widget at <paramref name="at"/> in this copy is named by inside its screen.</summary>
    public ReadOnlySpan<char> IdOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _text.AsSpan(_widgets[at].IdAt, _widgets[at].IdLength);
    }

    /// <summary>The registered ID of the kind the widget at <paramref name="at"/> is, such as <c>engine:button</c>.</summary>
    public ReadOnlySpan<char> KindOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _text.AsSpan(_widgets[at].KindAt, _widgets[at].KindLength);
    }

    /// <summary>
    /// What the widget at <paramref name="at"/> says: a label, the text of a field, or nothing for a
    /// container and for a kind whose content is rows.
    /// </summary>
    public ReadOnlySpan<char> TextOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _text.AsSpan(_widgets[at].TextAt, _widgets[at].TextLength);
    }

    /// <summary>
    /// The widget holding the one at <paramref name="at"/>, in the screen's own widget order, or
    /// <see cref="WidgetTree.NoWidget"/> for the root. It may be outside this copy's page.
    /// </summary>
    public int ParentOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].Parent;
    }

    /// <summary>
    /// The first child of the widget at <paramref name="at"/>, in the screen's own widget order, or
    /// <see cref="WidgetTree.NoWidget"/> when it has none. A widget's children sit in one run of that order,
    /// so this and <see cref="ChildCountOf"/> name all of them.
    /// </summary>
    public int FirstChildOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].FirstChild;
    }

    /// <summary>How many children the widget at <paramref name="at"/> holds.</summary>
    public int ChildCountOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].ChildCount;
    }

    /// <summary>Where the widget at <paramref name="at"/> sits in logical units.</summary>
    public LaidOutRect RectangleOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].Rectangle;
    }

    /// <summary>Where the widget at <paramref name="at"/> sits in the pixels of the target it was laid out for.</summary>
    public LaidOutRect PixelRectangleOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].PixelRectangle;
    }

    /// <summary>Whether the screen was showing the widget at <paramref name="at"/> at all.</summary>
    public bool IsShown(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].Shown;
    }

    /// <summary>
    /// Whether the widget at <paramref name="at"/> was turned off, so that a click on it would do nothing.
    /// A kind that cannot be turned off is never disabled.
    /// </summary>
    public bool IsDisabled(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].Disabled;
    }

    /// <summary>Whether the keyboard belonged to the widget at <paramref name="at"/>.</summary>
    public bool IsFocused(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].Focused;
    }

    private void Copy(WidgetTree tree, int widget, int at, int focused)
    {
        var childCount = tree.ChildCountOf(widget);
        ref var copied = ref _widgets[at];
        copied.IdLength = tree.TheIdLengthOf(widget);
        copied.IdAt = RoomFor(copied.IdLength);
        tree.WriteTheIdOf(widget, _text.AsSpan(copied.IdAt, copied.IdLength));
        copied.KindLength = Written(tree.IdOfKind(tree.KindOf(widget)).ToString(), out var kindAt);
        copied.KindAt = kindAt;
        copied.TextLength = Written(tree.TextOf(widget), out var textAt);
        copied.TextAt = textAt;
        copied.Parent = widget == WidgetTree.Root ? WidgetTree.NoWidget : tree.ParentOf(widget);
        copied.FirstChild = childCount == 0 ? WidgetTree.NoWidget : tree.ChildOf(widget, 0);
        copied.ChildCount = childCount;
        copied.Rectangle = tree.RectangleOf(widget);
        copied.PixelRectangle = tree.PixelRectangleOf(widget);
        copied.Shown = tree.IsShown(widget);
        copied.Disabled = !tree.IsEnabled(widget);
        copied.Focused = widget == focused;
    }

    private int Written(ReadOnlySpan<char> run, out int at)
    {
        at = RoomFor(run.Length);
        run.CopyTo(_text.AsSpan(at));
        return run.Length;
    }

    // Takes the next run of the character buffer, growing it when it is full, and answers where that run
    // starts. The buffer is kept across copies, so a warmed host grows it no further.
    private int RoomFor(int characters)
    {
        if (_written + characters > _text.Length)
        {
            Array.Resize(ref _text, Math.Max(_written + characters, _text.Length * 2));
        }

        var at = _written;
        _written += characters;
        return at;
    }

    private void ThrowIfNotInThisCopy(int at)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(at);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(at, Count);
    }

    private static void ThrowIfNotALimit(int limit)
    {
        if (limit is < 1 or > LargestLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                limit,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "A limit of {0} widgets is outside the 1 to {1} one copy of a screen holds.",
                    limit,
                    LargestLimit));
        }
    }
}
