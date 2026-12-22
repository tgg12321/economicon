// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.Render;

namespace Economicon.Host;

/// <summary>Borrowed for one draw only. Bindings have already been resolved for this input.</summary>
public readonly ref struct ViewFrame
{
    internal ViewFrame(IRenderer renderer, InputState input, InputBindings bindings, HostFrameReport report)
    {
        _report = report;
        Renderer = renderer;
        Input = input;
        Bindings = bindings;
    }

    /// <summary>Mark a visible response to a keyboard or mouse press in this picture.</summary>
    public void Respond()
    {
        _report.ResponseFrame = _report.PumpedFrame;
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
}
