// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Session;

namespace Economicon.RenderSmoke;

/// <summary>
/// The control serve a windowed host opens where its command line asked for one. Nothing is created
/// otherwise: no listener, no token, no connection file and no thread of its own. The run folder's own name
/// is the run ID, so a client finds the host through the discovery path it already uses for a served world.
/// </summary>
internal static class HostControl
{
    /// <summary>
    /// Opens the serve a host was asked for and starts accepting clients, or gives null where the command
    /// line named no run folder.
    /// </summary>
    /// <param name="runFolder">The folder to serve from, whose name is the run ID, or null for no control.</param>
    /// <param name="tick">Which tick the host's simulation has reached.</param>
    /// <param name="framesDrawn">How many frames the host has drawn, counted by the frame thread alone.</param>
    /// <param name="stop">Ends the host's frame loop, as a window close does.</param>
    /// <param name="error">Where the serve writes what went wrong with a client.</param>
    public static ControlServer? AskedFor(
        string? runFolder, Func<long> tick, Func<long> framesDrawn, Action stop, TextWriter error)
    {
        if (runFolder is null)
        {
            return null;
        }

        var folder = new DirectoryInfo(Path.GetFullPath(runFolder));
        folder.Create();
        var server = new ControlServer(
            folder.FullName,
            folder.Name,
            error,
            MethodsFor(tick, framesDrawn, stop),
            ControlServer.DefaultRequestCapacity);
        server.OpenTheServe();
        return server;
    }

    /// <summary>
    /// What a client may ask a hosted run to do. The names are ones <c>econ call</c> already knows, so the
    /// shipped client reaches a game host without a list of its own.
    /// </summary>
    public static IReadOnlyList<(string Name, ControlMethod Method)> MethodsFor(
        Func<long> tick, Func<long> framesDrawn, Action stop)
    {
        ArgumentNullException.ThrowIfNull(tick);
        ArgumentNullException.ThrowIfNull(framesDrawn);
        ArgumentNullException.ThrowIfNull(stop);
        return
        [
            ("world:tick", (in ControlRequest _, Utf8JsonWriter result) =>
            {
                result.WriteStartObject();
                result.WriteNumber("tick", tick());
                result.WriteNumber("framesDrawn", framesDrawn());
                result.WriteEndObject();
            }),
            ("host:stop", (in ControlRequest _, Utf8JsonWriter result) =>
            {
                stop();
                result.WriteStartObject();
                result.WriteBoolean("stopping", true);
                result.WriteEndObject();
            }),
        ];
    }
}
