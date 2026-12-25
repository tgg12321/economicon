// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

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
public sealed partial class ScreenCopy
{
    /// <summary>How many widgets a copy holds when the caller asks for no limit of its own.</summary>
    public const int DefaultLimit = 200;

    /// <summary>
    /// The most widgets one copy holds. Past the largest screen the repo builds, so that an agent can read
    /// any of them in one answer and still has to page a screen beyond them.
    /// </summary>
    public const int LargestLimit = 2_000;

    /// <summary>
    /// The most state fields one widget's kind may report. A kind declares its fields in its own code, so
    /// this is the boundary on a kind that reports per row or per point instead of per widget: it is refused
    /// by name rather than growing one widget's entry without end.
    /// </summary>
    public const int MostFieldsAKindReports = 16;

    private readonly ReportedState _state;
    private CopiedWidget[] _widgets = new CopiedWidget[DefaultLimit];
    private CopiedField[] _fields = new CopiedField[2 * DefaultLimit];
    private char[] _text = new char[4 * DefaultLimit];
    private int _written;
    private int _fieldCount;

    // Which kind is reporting right now and where its widget's fields begin, so that a kind reporting past
    // the boundary is refused by the ID of the kind that did it. Read inside one Take and never outside it.
    private NamespacedId _reportingKind;
    private int _reportingFieldAt;

    /// <summary>A copy that has taken no screen yet.</summary>
    public ScreenCopy() => _state = new ReportedState(this);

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
    /// <param name="fromRow">
    /// The row of each widget whose content is rows to start at, counted in the order that widget shows its
    /// rows, or <see cref="TheRowsOnShow"/> for the rows its last layout laid out. A page past the last row
    /// gives that widget no rows and still gives its total.
    /// </param>
    /// <param name="rowLimit">
    /// How many rows of any one widget this copy may hold, between 1 and <see cref="LargestRowLimit"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="frame"/> or <paramref name="from"/> is below zero, <paramref name="fromRow"/> is below
    /// <see cref="TheRowsOnShow"/>, or a limit is outside what one copy holds.
    /// </exception>
    /// <exception cref="InvalidOperationException"><paramref name="tree"/> has not been laid out.</exception>
    public void Take(
        WidgetTree tree,
        long frame,
        int from = 0,
        int limit = DefaultLimit,
        int fromRow = TheRowsOnShow,
        int rowLimit = DefaultRowLimit)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ArgumentOutOfRangeException.ThrowIfLessThan(fromRow, TheRowsOnShow);
        ThrowIfNotALimit(limit);
        ThrowIfNotARowLimit(rowLimit);

        var count = Math.Clamp(tree.Count - from, 0, limit);
        if (_widgets.Length < count)
        {
            Array.Resize(ref _widgets, Math.Max(count, _widgets.Length * 2));
        }

        // Nothing is answered from until every widget is in, so a copy the screen refused halfway through -
        // it has not been laid out, so it has no pixels - holds nothing rather than half a screen.
        Count = 0;
        _written = 0;
        _fieldCount = 0;
        _cellCount = 0;
        _rowCount = 0;
        From = from;
        RowLimit = rowLimit;
        var focused = tree.Focused;
        for (var at = 0; at < count; at++)
        {
            Copy(tree, from + at, at, focused, fromRow);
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

    /// <summary>
    /// How many fields the kind of the widget at <paramref name="at"/> reported about it. A kind that
    /// reports nothing of its own - a container, a label nothing is bound to - reports none.
    /// </summary>
    public int FieldCountOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].FieldCount;
    }

    /// <summary>
    /// Field <paramref name="field"/> of what the kind of the widget at <paramref name="at"/> reported, in
    /// the order the kind wrote them.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="at"/> is outside this copy, or that widget reported fewer fields than that.
    /// </exception>
    public ReportedField FieldOf(int at, int field)
    {
        ThrowIfNotInThisCopy(at);
        ArgumentOutOfRangeException.ThrowIfNegative(field);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(field, _widgets[at].FieldCount);
        ref var reported = ref _fields[_widgets[at].FieldAt + field];
        return new ReportedField(
            _text.AsSpan(reported.NameAt, reported.NameLength),
            reported.Kind,
            _text.AsSpan(reported.TextAt, reported.TextLength),
            reported.Whole);
    }

    // Takes one field a kind reported about the widget being copied. The name and the text are copied into
    // the copy's own buffer: a kind's name is a constant of its own, but its text is a run over state the
    // player goes on typing into, and the copy answers the frame it was taken at.
    internal void TakeAField(string name, ReportedFieldKind kind, ReadOnlySpan<char> text, long whole)
    {
        ArgumentNullException.ThrowIfNull(name);
        ThrowIfThatIsOneFieldTooMany();
        if (_fields.Length == _fieldCount)
        {
            Array.Resize(ref _fields, _fields.Length * 2);
        }

        ref var reported = ref _fields[_fieldCount++];
        reported.NameLength = Written(name, out var nameAt);
        reported.NameAt = nameAt;
        reported.TextLength = Written(text, out var textAt);
        reported.TextAt = textAt;
        reported.Whole = whole;
        reported.Kind = kind;
    }

    private void Copy(WidgetTree tree, int widget, int at, int focused, int fromRow)
    {
        var childCount = tree.ChildCountOf(widget);
        _reportingKind = tree.IdOfKind(tree.KindOf(widget));
        _reportingFieldAt = _fieldCount;
        tree.WriteTheStateOf(widget, _state);

        ref var copied = ref _widgets[at];
        copied.FieldAt = _reportingFieldAt;
        copied.FieldCount = _fieldCount - _reportingFieldAt;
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
        CopyTheRows(tree, widget, at, fromRow);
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

    private void ThrowIfThatIsOneFieldTooMany()
    {
        if (_fieldCount - _reportingFieldAt < MostFieldsAKindReports)
        {
            return;
        }

        throw new InvalidOperationException(
            string.Format(
                CultureInfo.InvariantCulture,
                "Widget kind '{0}' reports more than the {1} state fields one widget carries. A kind reports "
                + "what an agent reads the widget by, not what it holds per row or per point.",
                _reportingKind,
                MostFieldsAKindReports));
    }

    internal static void ThrowIfNotALimit(int limit)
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
