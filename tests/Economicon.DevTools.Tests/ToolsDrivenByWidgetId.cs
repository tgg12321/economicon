// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.UI;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The six UI control methods over a tools screen, wired up the way a game's program wires any screen it
/// serves: the screen's own tree behind a <see cref="ScreenReads"/>, every step a request by widget ID and
/// every answer read back out of the tree as JSON. This is the whole of how an agent drives the tools, with
/// no window and no graphics card at all (work/m5-devtools-console/goal.md, <i>Driven by widget ID</i>).
/// </summary>
internal sealed class ToolsDrivenByWidgetId : IDisposable
{
    private readonly ToolsScreen _screen;
    private readonly ScreenReads _reads = new();
    private readonly IReadOnlyList<(string Name, ControlMethod Method)> _methods;
    private readonly MemoryStream _written = new();

    private long _milliseconds;
    private long _frame;

    /// <summary>
    /// The methods over <paramref name="screen"/>, whose frames <paramref name="drawAFrame"/> draws: a
    /// request runs on the thread that draws and the tree is copied at a point of a later frame, so the
    /// frames an answer waits for are drawn from inside the request itself.
    /// </summary>
    internal ToolsDrivenByWidgetId(ToolsScreen screen, Action drawAFrame)
    {
        _screen = screen;
        _methods = ScreenControl.MethodsFor(
            () => screen.IsOpen ? _reads : null,
            () => ++_milliseconds,
            drawAFrame,
            (_, id, at) => screen.ClickAndGiveWhatIsBound(id, at));
    }

    /// <summary>
    /// Copies the frame's tree where a read taken between frames finds it, which a game's own frame does
    /// after it has laid the screen out.
    /// </summary>
    internal void ServeTheFrame() => _reads.ServeTheFrame(_screen.Tree, ++_frame);

    /// <summary>
    /// Asks one of the methods for something and answers the JSON it wrote, exactly as a control client
    /// reads it off the wire.
    /// </summary>
    /// <param name="method">The method's name, as <c>econ call</c> spells it.</param>
    /// <param name="arguments">The arguments object's JSON, or null where the method takes none.</param>
    internal string Ask(string method, string? arguments = null)
    {
        var found = _methods.Single(entry => string.Equals(entry.Name, method, StringComparison.Ordinal));
        _written.SetLength(0);
        var writer = new Utf8JsonWriter(_written);
        found.Method(
            new ControlRequest(
                method, default, arguments is null ? default : Encoding.UTF8.GetBytes(arguments)),
            writer);
        writer.Flush();
        return Encoding.UTF8.GetString(_written.GetBuffer(), 0, (int)_written.Length);
    }

    public void Dispose()
    {
        _reads.Dispose();
        _written.Dispose();
    }
}
