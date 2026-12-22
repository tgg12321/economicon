// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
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
    /// <param name="methods">
    /// What a client may ask this run to do, each with the name it answers to, made from the run folder once
    /// it exists so a method can write a picture into it.
    /// </param>
    /// <param name="error">Where the serve writes what went wrong with a client.</param>
    public static ControlServer? AskedFor(
        string? runFolder,
        Func<string, IReadOnlyList<(string Name, ControlMethod Method)>> methods,
        TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(methods);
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
            methods(folder.FullName),
            ControlServer.DefaultRequestCapacity);
        server.OpenTheServe();
        return server;
    }

    /// <summary>
    /// What a client may ask a hosted run to do. The names are ones <c>econ call</c> already knows, so the
    /// shipped client reaches a game host without a list of its own.
    /// </summary>
    /// <param name="ticks">The run the methods drive.</param>
    /// <param name="stop">What ends the host.</param>
    /// <param name="runFolder">The folder a screenshot is written into, which is already there.</param>
    public static IReadOnlyList<(string Name, ControlMethod Method)> MethodsFor(
        DrivenTicks ticks, Action stop, string runFolder)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        ArgumentNullException.ThrowIfNull(stop);
        ArgumentException.ThrowIfNullOrEmpty(runFolder);

        return
        [
            ("world:tick", (in ControlRequest _, Utf8JsonWriter result) =>
            {
                result.WriteStartObject();
                result.WriteNumber("tick", ticks.Tick);
                result.WriteNumber("framesDrawn", ticks.FramesDrawn);
                result.WriteEndObject();
            }),
            ("world:pause", (in ControlRequest _, Utf8JsonWriter result) =>
                WriteBoundary(result, ticks.Pause(), paused: true)),
            ("world:resume", (in ControlRequest _, Utf8JsonWriter result) =>
                WriteBoundary(result, ticks.Resume(), paused: false)),
            ("world:step", (in ControlRequest _, Utf8JsonWriter result) =>
                WriteBoundary(result, ticks.Step(1), paused: true)),
            ("world:run-to", (in ControlRequest request, Utf8JsonWriter result) =>
                WriteBoundary(result, ticks.RunTo(TickAsked(request)), paused: true)),
            ("world:state-hash", (in ControlRequest _, Utf8JsonWriter result) =>
            {
                var (tick, hash) = ticks.StateHash();
                result.WriteStartObject();
                result.WriteNumber("tick", tick);
                result.WriteString("stateHash", hash.ToString("x16", CultureInfo.InvariantCulture));
                result.WriteEndObject();
            }),
            ("world:screenshot", ScreenshotsOf(ticks, runFolder)),
            ("host:stop", (in ControlRequest _, Utf8JsonWriter result) =>
            {
                stop();
                result.WriteStartObject();
                result.WriteBoolean("stopping", true);
                result.WriteEndObject();
            }),
        ];
    }

    // Each screenshot of a run gets a file of its own, as the pictures of a field do, so a client asking
    // twice at one tick overwrites nothing.
    private static ControlMethod ScreenshotsOf(DrivenTicks ticks, string runFolder)
    {
        var taken = 0;
        return (in ControlRequest _, Utf8JsonWriter result) =>
        {
            var tick = ticks.Tick;
            taken++;
            var file = Path.Combine(
                runFolder, string.Create(CultureInfo.InvariantCulture, $"screenshot-{taken}-tick{tick}.png"));
            var (picture, frame, shownTick) = ticks.Screenshot(file);
            result.WriteStartObject();
            result.WriteNumber("tick", tick);
            if (shownTick is { } published)
            {
                result.WriteNumber("shownTick", published);
            }
            else
            {
                result.WriteNull("shownTick");
            }

            result.WriteNumber("frame", frame);
            result.WriteString("path", picture.Path);
            result.WriteNumber("width", picture.Width);
            result.WriteNumber("height", picture.Height);

            // Read from the file itself, so an answer only says a picture is there once it is complete.
            result.WriteNumber("bytes", new FileInfo(picture.Path).Length);
            result.WriteEndObject();
        };
    }

    private static void WriteBoundary(Utf8JsonWriter result, long tick, bool paused)
    {
        result.WriteStartObject();
        result.WriteNumber("tick", tick);
        result.WriteBoolean("paused", paused);
        result.WriteEndObject();
    }

    // The host reads the one argument it takes itself: the client's own reader belongs to a command line's
    // catalogue of methods and their arguments, which a game host has no use for.
    private static long TickAsked(in ControlRequest request)
    {
        // A client that names no arguments at all sends none, and a reader over no bytes throws rather than
        // reading nothing, so the empty case is answered before one is made.
        if (request.Arguments.IsEmpty)
        {
            throw NeedsATick();
        }

        var reader = new Utf8JsonReader(request.Arguments.Span);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw NeedsATick();
        }

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var wanted = reader.ValueTextEquals("tick"u8);
            if (!reader.Read())
            {
                break;
            }

            if (!wanted)
            {
                reader.Skip();
                continue;
            }

            return reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var tick)
                ? tick
                : throw new InvalidOperationException("the tick to run to must be a whole number.");
        }

        throw NeedsATick();
    }

    private static InvalidOperationException NeedsATick() =>
        new("this run needs the tick to run to, named 'tick'.");
}
