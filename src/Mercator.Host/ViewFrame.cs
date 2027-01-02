// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using Mercator.Render;

namespace Mercator.Host;

/// <summary>Borrowed for one draw only. Bindings have already been resolved for this input.</summary>
public readonly ref struct ViewFrame
{
    internal ViewFrame(
        IRenderer renderer, InputState input, InputBindings bindings, HostFrameReport report,
        float displayScale, int interfaceScalePercent,
        (int Width, int Height) sizeInPixels, (int Width, int Height) sizeInWindowUnits, TimeSpan time)
    {
        _report = report;
        Renderer = renderer;
        Input = input;
        Bindings = bindings;
        DisplayScale = displayScale;
        InterfaceScalePercent = interfaceScalePercent;
        SizeInPixels = sizeInPixels;
        SizeInWindowUnits = sizeInWindowUnits;
        Time = time;
    }

    /// <summary>
    /// Mark a visible response to this frame's input in this picture. The frame it is called in is the frame
    /// the report names, so a response to something no press carried - the pointer moving onto a widget, or
    /// the wheel turning - is reported as well as a response to a press.
    /// </summary>
    public void Respond()
    {
        _report.ResponseFrame = _report.HostFrame;
    }

    /// <summary>
    /// Report what binding a view model to this picture cost: the row values it applied from the newest
    /// publication, the positions it compared, and the visible rows it read again. A frame's counts are the
    /// sum over its views, so an agent reads a frame's binding work out of the report as JSON.
    /// </summary>
    public void ReportBinding(int changesApplied, int rowsCompared, int rowsRebuilt)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(changesApplied);
        ArgumentOutOfRangeException.ThrowIfNegative(rowsCompared);
        ArgumentOutOfRangeException.ThrowIfNegative(rowsRebuilt);
        _report.BindingChanges += changesApplied;
        _report.RowsCompared += rowsCompared;
        _report.RowsRebuilt += rowsRebuilt;
    }

    private readonly HostFrameReport _report;

    /// <summary>The active drawing surface. Only the host begins and ends frames.</summary>
    public IRenderer Renderer { get; }

    /// <summary>Input as of this pump.</summary>
    public InputState Input { get; }

    /// <summary>Resolved actions. Only the host should resolve these.</summary>
    public InputBindings Bindings { get; }

    /// <summary>
    /// How many pixels the display puts on a point of interface, as the window reports it, or as the host was
    /// told for a target with no window. Interface sizes itself from this and the player's own multiplier.
    /// </summary>
    public float DisplayScale { get; }

    /// <summary>
    /// How much larger or smaller the player asked for the interface, as a percentage, which a layout
    /// multiplies <see cref="DisplayScale"/> by. A host with no player settings reads the percentage of a
    /// player who asked for no change.
    /// </summary>
    public int InterfaceScalePercent { get; }

    /// <summary>Width and height in pixels of the picture being drawn.</summary>
    public (int Width, int Height) SizeInPixels { get; }

    /// <summary>
    /// Width and height of the same picture in the units the window reports a pointer in, which differ from
    /// its pixels on a scaled display: the two sizes together are what turns a pointer's position into the
    /// pixel it is over.
    /// </summary>
    public (int Width, int Height) SizeInWindowUnits { get; }

    /// <summary>
    /// The time this frame shows, which everything that moves is drawn at: since the host was made or, in a
    /// recording of frames, from the frame's number.
    /// </summary>
    public TimeSpan Time { get; }
}
