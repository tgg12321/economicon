// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a game host: the smoke
// program and the sample both include this folder (their .csproj files link it), so there is one copy of the
// logic and no assembly between them. An engine library cannot hold it - a presentation project reaches no
// project that writes sim state (PresentationArchitectureTests), and the serve needs Economicon.Session -
// so the programs that compose both are where it lives (work/m4-control-screenshots/progress.md, T9).

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Session;

namespace Economicon.DrivenHost;

/// <summary>
/// The control serve a windowed host opens where its command line asked for one. Nothing is created
/// otherwise: no listener, no token, no connection file and no thread of its own. The run folder's own name
/// is the run ID, so a client finds the host through the discovery path it already uses for a served world.
/// </summary>
internal static class HostControl
{
    // The names of the methods below whose answer is the host's own counters and nothing else: the tick, the
    // frames drawn and what they cost, and the report of the frame last submitted. Read by
    // TheMethodsAFrameAnswers, which is what a console inside a frame is given. A property and not a static
    // field: a presentation assembly compiles this folder and keeps no static state of its own
    // (PresentationArchitectureTests), and the names are read once as a run opens its serve.
    private static string[] AnsweredInsideAFrame => ["world:tick", "host:frame"];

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
                var (longest, timed, untimed) = ticks.FramesSinceTheLastReading();
                result.WriteStartObject();
                result.WriteNumber("tick", ticks.Tick);
                result.WriteNumber("framesDrawn", ticks.FramesDrawn);

                // What the run's frames cost since this was last asked, which is what the cost of a capture
                // is held against: the same three numbers a picture answers, over the stretch between asks.
                result.WriteNumber("longestFrameMilliseconds", longest.TotalMilliseconds);
                result.WriteNumber("framesTimed", timed);
                result.WriteNumber("framesUntimed", untimed);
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
            ("world:query", TheStateOf(ticks)),
            ("host:frame", TheFrameOf(ticks)),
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

    /// <summary>
    /// Which of <see cref="MethodsFor"/>'s methods may be run from inside a frame of the run, which is where
    /// a console drawn over the running screen runs its lines: the ones answered out of the host's own
    /// counters. Every other method either reads a store, which the simulation thread owns and answers at a
    /// tick boundary, or waits for a frame of its own, which cannot be drawn from inside one.
    /// </summary>
    /// <param name="methods">What the run serves its clients, as <see cref="MethodsFor"/> answered it.</param>
    public static IReadOnlyList<(string Name, ControlMethod Method)> TheMethodsAFrameAnswers(
        IReadOnlyList<(string Name, ControlMethod Method)> methods)
    {
        ArgumentNullException.ThrowIfNull(methods);
        var inside = AnsweredInsideAFrame;
        var answered = new List<(string Name, ControlMethod Method)>(inside.Length);
        for (var i = 0; i < methods.Count; i++)
        {
            if (Array.IndexOf(inside, methods[i].Name) >= 0)
            {
                answered.Add(methods[i]);
            }
        }

        return answered;
    }

    // The frame the host last submitted, passes and all, so an agent reads what a profiler screen shows of
    // the frame as numbers rather than off a widget's text (.claude/rules/visibility.md).
    private static ControlMethod TheFrameOf(DrivenTicks ticks) =>
        (in ControlRequest _, Utf8JsonWriter result) => result.WriteRawValue(ticks.FrameReportJson());

    // A page of the run's own state, answered by its simulation owner between two ticks: nothing reads a
    // store on the frame thread, so the asking waits on that owner while the run goes on drawing.
    private static ControlMethod TheStateOf(DrivenTicks ticks) =>
        (in ControlRequest request, Utf8JsonWriter result) =>
        {
            var (query, page) = AskedState.In(request);
            var (tick, answer) = ticks.StateAnswer(query, page);
            result.WriteStartObject();
            result.WriteNumber("tick", tick);

            // The engine's own writer wrote it, so a page out of a window and a page out of a served world
            // are the same bytes (visibility rule, src/Economicon.Cli/ServedWorld.Queries.cs).
            result.WritePropertyName("state");
            result.WriteRawValue(answer);
            result.WriteEndObject();
        };

    // Each screenshot of a run gets a file of its own, as the pictures of a field do, so a client asking
    // twice at one tick overwrites nothing.
    private static ControlMethod ScreenshotsOf(DrivenTicks ticks, string runFolder)
    {
        var taken = 0;
        return (in ControlRequest request, Utf8JsonWriter result) =>
        {
            var wanted = PictureAsked(request);
            var asked = ViewIn(wanted);
            var pressing = wanted.Press is { } action ? new NamespacedId(action) : (NamespacedId?)null;
            var tick = ticks.Tick;
            taken++;
            var file = Path.Combine(
                runFolder, string.Create(CultureInfo.InvariantCulture, $"screenshot-{taken}-tick{tick}.png"));
            // Before the picture and after the file is named: the press is answered by a frame of its own,
            // which is then the frame the picture is taken from.
            if (pressing is { } press)
            {
                ticks.Press(press);
            }

            var taking = asked is { } view
                ? ticks.Screenshot(file, view.View, view.Width, view.Height)
                : ticks.Screenshot(file);
            WriteThePicture(result, tick, asked?.View, pressing, taking);
        };
    }

    // What a client is told about the picture it asked for: the tick the run was at, what was drawn and
    // pressed for it, the frame it holds, where the file is, and what taking it cost the run.
    private static void WriteThePicture(
        Utf8JsonWriter result,
        long tick,
        NamespacedId? view,
        NamespacedId? pressed,
        Screenshotted taking)
    {
        var (picture, frame, shownTick, took, longestFrame, framesTimed, framesUntimed) = taking;
        result.WriteStartObject();
        result.WriteNumber("tick", tick);
        WriteIdOrNull(result, "view", view);
        WriteIdOrNull(result, "pressed", pressed);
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

        // What the owner's PC timing acceptance is read from: a second for the file and no stalled frame
        // while it is written (work/m4-control-screenshots/goal.md). Answered with every picture, so the
        // evidence is beside the capture it belongs to rather than in a report written at the end.
        result.WriteNumber("tookMilliseconds", took.TotalMilliseconds);
        result.WriteNumber("longestFrameMilliseconds", longestFrame.TotalMilliseconds);
        result.WriteNumber("framesTimed", framesTimed);
        result.WriteNumber("framesUntimed", framesUntimed);
        result.WriteEndObject();
    }

    private static void WriteIdOrNull(Utf8JsonWriter result, string name, NamespacedId? id)
    {
        if (id is { } named)
        {
            result.WriteString(name, named.ToString());
        }
        else
        {
            result.WriteNull(name);
        }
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
        if (!AskedArguments.TryOpen(request, out var reader))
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

    // A screenshot of a view needs all three or none of them: a size without a view has nothing to draw, and
    // a view without a size has nowhere to draw into, so neither is read as a picture of the window.
    private static (NamespacedId View, int Width, int Height)? ViewIn(
        (string? View, long? Width, long? Height, string? Press) asked)
    {
        var (view, width, height, _) = asked;
        if (view is null && width is null && height is null)
        {
            return null;
        }

        if (view is null)
        {
            throw new InvalidOperationException("a screenshot of a size needs the view it is of, named 'view'.");
        }

        if (width is null)
        {
            throw new InvalidOperationException("a screenshot of a view needs its width in pixels, named 'width'.");
        }

        if (height is null)
        {
            throw new InvalidOperationException("a screenshot of a view needs its height in pixels, named 'height'.");
        }

        return (new NamespacedId(view), PixelsFit(width.Value, "width"), PixelsFit(height.Value, "height"));
    }

    private static (string? View, long? Width, long? Height, string? Press) PictureAsked(in ControlRequest request)
    {
        if (!AskedArguments.TryOpen(request, out var reader))
        {
            return (null, null, null, null);
        }

        string? view = null;
        long? width = null;
        long? height = null;
        string? press = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var named = reader.ValueTextEquals("view"u8);
            var wide = reader.ValueTextEquals("width"u8);
            var tall = reader.ValueTextEquals("height"u8);
            var pressed = reader.ValueTextEquals("press"u8);
            if (!reader.Read())
            {
                break;
            }

            if (named)
            {
                view = reader.GetString();
            }
            else if (wide)
            {
                width = PixelsRead(ref reader, "width");
            }
            else if (tall)
            {
                height = PixelsRead(ref reader, "height");
            }
            else if (pressed)
            {
                press = reader.GetString();
            }
            else
            {
                reader.Skip();
            }
        }

        return (view, width, height, press);
    }

    // A side is counted in whole pixels, so a number too big to be one is refused here rather than cut down
    // to whatever its low bits are: a picture of a size nobody asked for is worse than a refusal.
    private static int PixelsFit(long pixels, string what) =>
        pixels is >= int.MinValue and <= int.MaxValue
            ? (int)pixels
            : throw new InvalidOperationException(
                $"the {what} of a screenshot is {pixels.ToString(CultureInfo.InvariantCulture)} pixels, more than a picture can be.");

    private static long PixelsRead(ref Utf8JsonReader reader, string what) =>
        reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var pixels)
            ? pixels
            : throw new InvalidOperationException($"the {what} of a screenshot must be a whole number.");
}
