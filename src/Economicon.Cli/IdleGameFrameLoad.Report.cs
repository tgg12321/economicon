// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Platform;
using IdleGame;

namespace Economicon.Cli;

/// <summary>
/// What the idle game's drawn scene says of itself: the shape its baseline is stored under, the promises only
/// the scene can check, and the report an agent reads to see what the frames really drew
/// (.claude/rules/visibility.md).
/// </summary>
internal sealed partial class IdleGameFrameLoad
{
    /// <summary>The bytes the glyph thread allocated, which no frame of the scene pays for.</summary>
    internal long BytesTheGlyphThreadAllocated => _glyphs?.BytesAllocated ?? 0;

    /// <summary>
    /// The shape this pass's times belong to beside the machine: a pass on another backend, at another size
    /// or at another queue depth measured different work and is not read against this one's history.
    /// </summary>
    internal string MeasuredUnder() => DrawnUnder.Line(_host?.GpuBackend, Width, Height, FramesInFlight);

    /// <summary>
    /// What only the scene can check: that every measured frame drew the whole yard from a published tick,
    /// that the game went on publishing new ticks while they drew, that no frame waited on the GPU for its
    /// own submission, that neither side of a publication ever waited, and that the screen stayed whole.
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_framesWithNoPublicationTick != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_framesWithNoPublicationTick} measured frames drew no published tick of the game."));
        }

        if (_framesShortOfTheYard != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_framesShortOfTheYard} measured frames drew fewer than the yard's {_workshops.Drawn} workshops."));
        }

        if (_lastShownTick <= _firstShownTick)
        {
            faults.Add(FormattableString.Invariant(
                $"The game published no tick past {_firstShownTick} while the measured frames drew, so every frame drew one publication over and over."));
        }

        if (_frameWaits != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_frameWaits} measured frames waited on the GPU for their own submission instead of leaving it in flight."));
        }

        if (this.PublicationWaits != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"The frame and the simulation waited {this.PublicationWaits} times to hand a publication over, and a frame never waits for the simulation."));
        }

        if (_screens.GlyphsPending != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_screens.GlyphsPending} of the screen's glyphs were still unrasterized when the pass ended, so the measured frames drew a screen with words missing."));
        }

        if (_glyphs?.Failure is { } failure)
        {
            faults.Add($"The glyph thread failed: {failure.Message}");
        }

        if (_appliedRate != CatchUp.TicksPerSecond)
        {
            faults.Add(FormattableString.Invariant(
                $"The game played at {_appliedRate} ticks a second and not the {CatchUp.TicksPerSecond} it runs at."));
        }

        return faults;
    }

    /// <summary>What the last frame of the pass drew and what the window held, as one JSON object.</summary>
    internal string Report()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("backend", _host.GpuBackend);
            json.WriteString("device", _host.GpuDevice);
            json.WriteString("sdlVersion", App.SdlVersion);
            json.WriteString("presentMode", "offscreen");
            json.WriteNumber("framesInFlight", FramesInFlight);
            json.WriteNumber("width", Width);
            json.WriteNumber("height", Height);
            WriteTheGame(json);
            WriteTheScreen(json);
            WriteTheMeasuredFrames(json);
            json.WritePropertyName("frame");
            json.WriteRawValue(_host.Report.ToJson());
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    // How often either side of the yard's publication blocked, spun or retried handing it over: the one
    // hand-over of the game's two that states its own waits.
    private long PublicationWaits =>
        _workshops.Handover.ReaderWaits + _workshops.Handover.SimWaits;

    // The game the frames drew: the packs it was opened from, the crowd standing in its yard and the tick
    // the simulation had reached when the pass ended.
    private void WriteTheGame(Utf8JsonWriter json)
    {
        json.WriteStartObject("game");
        json.WriteStartArray("packs");
        foreach (var pack in _packs.Packs)
        {
            json.WriteStringValue(pack.Manifest.Id);
        }

        json.WriteEndArray();
        json.WriteNumber("workshopsStanding", Crowd.Workshops);
        json.WriteNumber("workshopsDrawn", _workshops.Drawn);
        json.WriteNumber("ticksPerSecond", _appliedRate);
        json.WriteNumber("sessionTick", _host.Tick);
        json.WriteNumber("publicationWaits", this.PublicationWaits);
        json.WriteEndObject();
    }

    // The screen over the yard: which one, in which look and wording, how much of it a frame drew, and the
    // widget tree itself, which is how an agent reads a screen without a window.
    private void WriteTheScreen(Utf8JsonWriter json)
    {
        json.WriteStartObject("screen");
        json.WriteString("shown", _screens.Screen?.ToString());
        json.WriteString("look", _screens.LookInUse?.ToString());
        json.WriteString("language", _screens.LanguageInUse);
        json.WriteNumber("widgets", _screens.Widgets);
        json.WriteNumber("glyphsDrawn", _screens.GlyphsDrawn);
        json.WriteNumber("glyphsPending", _screens.GlyphsPending);
        json.WriteNumber("spritesDrawn", _screenSprites);
        json.WritePropertyName("tree");
        json.WriteRawValue(_screens.TreeAsJson(_frames) ?? "null");
        json.WriteEndObject();
    }

    // What the measured window held: the frames of each kind, the ticks they drew, and the slowest completed
    // frame as it was submitted, which is the only frame whose numbers can be read against its own interval.
    private void WriteTheMeasuredFrames(Utf8JsonWriter json)
    {
        json.WriteStartObject("measuredFrames");
        json.WriteNumber("setupFrames", _setupFrames);
        json.WriteNumber("warmUpFrames", int.Min(_frames, Warmup));
        json.WriteNumber("measuredFrames", _measuredFrames);
        json.WriteNumber("completions", _pass?.Completions ?? 0);
        json.WriteNumber("framesWithNoPublicationTick", _framesWithNoPublicationTick);

        // Not a fault: a frame the game's views are spread over two ticks on still drew the game, it drew
        // the yard at one tick and the screen's numbers at the tick before (IdleGameFrameLoad.Frame).
        json.WriteNumber("framesWithViewsOnDifferentTicks", _framesWithViewsOnDifferentTicks);
        json.WriteNumber("viewsShown", _host.Report.ViewsShown);
        json.WriteNumber("framesShortOfTheYard", _framesShortOfTheYard);
        json.WriteNumber("frameWaits", _frameWaits);
        json.WriteNumber("firstShownTick", _firstShownTick);
        json.WriteNumber("lastShownTick", _lastShownTick);

        // Everything that thread has ever allocated, setup's whole atlas among it. What the pass is judged on
        // is the difference between a reading before the window and one after it, which is zero on a pass
        // whose glyphs were all rasterized before the first measured frame
        // (ScenarioMeasurement.AllocatedOnOtherThreads).
        json.WriteNumber("glyphThreadBytesSinceItStarted", this.BytesTheGlyphThreadAllocated);
        json.WriteNumber(
            "waitedForFramesInFlightMilliseconds",
            (_pass?.WaitedForFramesInFlight ?? TimeSpan.Zero).TotalMilliseconds);
        var slowest = _pass?.Slowest ?? default;
        json.WriteStartObject("slowestCompletedFrame");
        json.WriteNumber("submittedFrame", slowest.SubmittedFrame);
        json.WriteNumber("shownTick", slowest.ShownTick ?? -1);
        json.WriteNumber("frameTimeMilliseconds", (_pass?.SlowestFrameTime ?? TimeSpan.Zero).TotalMilliseconds);
        json.WriteNumber("cpuFrameTimeMilliseconds", slowest.CpuFrameTime.TotalMilliseconds);
        json.WriteNumber("cpuTimeToSubmitMilliseconds", slowest.CpuTimeToSubmit.TotalMilliseconds);
        json.WriteNumber("drawCalls", slowest.DrawCalls);
        json.WriteNumber("spritesDrawn", slowest.SpritesDrawn);
        json.WriteNumber("meshInstancesDrawn", slowest.MeshInstancesDrawn);
        json.WriteEndObject();
        json.WriteEndObject();
    }
}
