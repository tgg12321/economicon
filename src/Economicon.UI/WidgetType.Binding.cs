// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

public abstract partial class WidgetType
{
    /// <summary>
    /// Binds the state of one widget of this kind to the view model property and command the layout file
    /// wrote on it, by handing that state to <paramref name="binding"/>. Called once per widget as a screen is
    /// built, never on a frame, and only after a load that reported nothing, so the names it carries are names
    /// the screen's view model has. A widget the file bound nothing to passes through it unchanged, so a kind
    /// binds whatever it was written with and asks no questions; a kind that binds nothing leaves this alone.
    /// </summary>
    protected internal virtual void Bind(WidgetTree tree, int widget, WidgetBinding binding)
    {
    }

    /// <summary>
    /// How many columns a widget of this kind shows, for a kind that shows rows in columns, or null for a
    /// kind that shows none. A load checks it against the columns of the list property the file bound to the
    /// widget, so a table short of a column, or a list bound to rows of several, is a fault of the pack and
    /// never a screen that throws as it opens.
    /// </summary>
    protected internal virtual int? ColumnsShown(WidgetDef written) => null;

    /// <summary>
    /// Which column of the rows a widget of this kind reads, for a kind that reads one column of rows of
    /// several rather than all of them, which is what a bar chart does; null for every other kind, and for a
    /// widget whose file wrote no column a kind could read, which the kind itself reported. A load checks it
    /// against the rows the file bound, so a bar chart standing for a column those rows have not is a fault
    /// of the pack rather than a screen that throws as it opens.
    /// </summary>
    protected internal virtual int? ColumnReadOfTheRows(WidgetDef written) => null;

    /// <summary>
    /// Whether <see cref="StateFrom"/> reads the binding it is handed, as a table does, which takes its columns
    /// off the rows it is made over. The state of such a kind is made on the frame thread as the screen is bound
    /// (<see cref="BuiltScreen.Bind"/>), because the view model is that thread's. A kind that answers false has
    /// its state made ahead, on whatever thread builds the screen (<see cref="ScreenLibrary.Build"/>), which
    /// costs the frame that shows it nothing; it binds that state in <see cref="Bind"/>. True unless a kind says
    /// otherwise, which is always right and only slower.
    /// </summary>
    protected internal virtual bool StateReadsTheViewModel => true;

    /// <summary>
    /// The state one widget of this kind keeps, built from the properties a layout file set on it and from
    /// the rows it was bound to (<see cref="WidgetBinding.Rows"/>), which a kind built over a source reads
    /// here rather than in <see cref="Bind"/>. Called only after a load that reported nothing, so what
    /// <see cref="ReportWhatItCannotUse"/> let through is what arrives here. A kind the tree lays out itself
    /// keeps no state and answers nothing. <paramref name="face"/> is the font the screen's text is measured
    /// and drawn in, at <paramref name="pixelSize"/> logical pixels. A kind that answers false to
    /// <see cref="StateReadsTheViewModel"/> is called on any thread and touches nothing but what it is handed.
    /// </summary>
    protected internal virtual object? StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize) => null;
}
