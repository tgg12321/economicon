// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using SampleBasePack;

namespace SampleScene.Run;

/// <summary>
/// What one run of the sample drew, as the only thing it writes: what it was asked for, the packs it found,
/// the picture's size, how many frames it drew, how many sprites reached the GPU and which tick's figures the
/// last of them showed. An agent reads it to see the run worked without a window being opened (design
/// principle 7), and matches it against the capture it asked for.
/// </summary>
/// <param name="ContentRoot">The folder the run looked for its packs in.</param>
/// <param name="Packs">The packs it loaded, in load order.</param>
/// <param name="Variant">Whether the sample's data mod was loaded over its base pack, as the line named it.</param>
/// <param name="Seed">The world seed the run was given, which is what makes two runs draw the same scene.</param>
/// <param name="Capture">The picture the run wrote, or null for a run that opened a window instead.</param>
/// <param name="Width">How wide the picture is, in pixels.</param>
/// <param name="Height">How tall the picture is, in pixels.</param>
/// <param name="Frames">How many frames the run drew.</param>
/// <param name="RequestedTick">The earliest tick the run was asked to show.</param>
/// <param name="PublicationTick">The tick whose figures the last frame showed, or null if none had arrived.</param>
/// <param name="SpritesDrawn">How many sprites the last frame put on the GPU.</param>
/// <param name="SpritesSkipped">How many it skipped, a picture not having reached the GPU yet.</param>
/// <param name="FiguresDrawn">How many of those sprites were figures of the scene rather than glyphs.</param>
/// <param name="GlyphsDrawn">How many glyphs of the shown tick the last frame wrote over the scene.</param>
/// <param name="GlyphsPending">How many it could not write yet, their pictures not being rasterized.</param>
/// <param name="DevelopmentTools">
/// Whether this run composed the engine's development tools, which is what mod-development mode turns on.
/// False is the game exactly as it ships: no pack of theirs in the load order, no assembly of theirs loaded
/// and no frame of theirs drawn. A build of the program that left the tools out is never anything else.
/// </param>
/// <param name="ToolsDrawn">What the last frame drew of those tools over the scene, nothing when closed.</param>
/// <param name="TunablesListed">
/// What the tools' tunables panel lists: every tunable of the run's own world with its type, range and
/// value, one to a line. Null is a run that composed no tools, which has no panel.
/// </param>
/// <param name="Reloads">
/// What the reloads of the run's own pack folders came to: how many the engine's driver recorded and why the
/// world is still running on the content it had, where the last of them never came into use. Nothing at all
/// for a run that watched no folder, which is every run with mod-development mode off.
/// </param>
/// <param name="SteadyFrames">
/// How many frames the run drew after the first one that showed the whole scene: the frames a game spends
/// its life drawing, when nothing is loading any more.
/// </param>
/// <param name="SteadyFrameBytes">
/// The bytes the frame thread allocated over those frames together, or null where there were none to count.
/// Nothing allocates per frame, so a run that drew any of them reports 0.
/// </param>
/// <param name="GpuBackend">The graphics API the pictures were drawn with, or null without a renderer.</param>
/// <param name="Host">
/// The host's own frame report as it wrote it: pass order, submitted frames against completed-frame timing,
/// draw, instance and glyph counts and the pumped and response frames of injected input. Nested whole so the
/// run adds nothing to it and nothing of it is lost.
/// </param>
/// <param name="MomentReport">
/// The folder the moment report this run collected went to, or null where it collected none. An agent reads
/// it to find the bundle without watching the window the note was typed in.
/// </param>
/// <param name="Scrubbing">
/// What the playback of a scrubbing run is doing - the recording it opened, where it stands, where it is
/// going and anything that stopped or refused it - or null for a run that plays a world of its own. An agent
/// reads it to follow a jump it asked for by widget ID with no window open.
/// </param>
internal sealed record SampleSceneReport(
    string ContentRoot,
    IReadOnlyList<string> Packs,
    string Variant,
    int Seed,
    string? Capture,
    int Width,
    int Height,
    int Frames,
    long RequestedTick,
    long? PublicationTick,
    int SpritesDrawn,
    int SpritesSkipped,
    int FiguresDrawn,
    int GlyphsDrawn,
    int GlyphsPending,
    bool DevelopmentTools,
    ToolsDrawn ToolsDrawn,
    string? TunablesListed,
    ReloadsSeen Reloads,
    int SteadyFrames,
    long? SteadyFrameBytes,
    string? GpuBackend,
    string Host,
    string? MomentReport = null,
    ScrubbedRecording? Scrubbing = null)
{
    /// <summary>How many figures the scene publishes, which is what a run has to draw to show a whole scene.</summary>
    public const int Figures = SampleSceneModule.DefaultFigures;

    /// <summary>
    /// What this program's steady frames allocate, in bytes: nothing, whichever build it is and whether or
    /// not mod-development mode is on (.claude/rules/performance.md). Both builds hold their own runs to
    /// this one number, which is how a build that ships the tools is shown to cost no more per frame than
    /// one that left them out (work/m5-mod-dev-mode/goal.md, *Done when*, "Off means absent").
    /// </summary>
    public const long BytesSteadyFramesAllocate = 0;

    /// <summary>
    /// Whether the run drew the scene it was asked for: every figure, the tick over them with no glyph left
    /// to rasterize, and a publication at or past the tick the line asked to see. Only such a run writes a
    /// picture, so nothing that failed to render can be read as a scene that happened to be empty.
    /// </summary>
    /// <remarks>
    /// A scrubbing run draws no scene of its own (<c>SampleSceneRun.ThePlaybackOf</c>), so what it is held to
    /// instead is its playback: a recording open and nothing that stopped it. Which tick it stands at is the
    /// developer's own business - a run left on an early tick by the last jump asked for is a run that did
    /// what it was told.
    /// </remarks>
    public bool Complete =>
        this.Scrubbing is { } playback
            ? playback.Recording.Length > 0 && playback.Stopped is null
            : this.FiguresDrawn >= Figures
                && this.GlyphsDrawn > 0
                && this.GlyphsPending == 0
                && this.PublicationTick >= this.RequestedTick;

    /// <summary>The report as one line of JSON, written by hand so no reflecting serializer is needed.</summary>
    public string ToJson()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("contentRoot", this.ContentRoot);
            json.WriteStartArray("packs");
            foreach (var pack in this.Packs)
            {
                json.WriteStringValue(pack);
            }

            json.WriteEndArray();
            json.WriteString("variant", this.Variant);
            json.WriteNumber("seed", this.Seed);
            json.WriteString("capture", this.Capture);
            json.WriteNumber("width", this.Width);
            json.WriteNumber("height", this.Height);
            json.WriteNumber("frames", this.Frames);
            json.WriteNumber("requestedTick", this.RequestedTick);
            WriteNumberOrNull(json, "publicationTick", this.PublicationTick);
            json.WriteNumber("spritesDrawn", this.SpritesDrawn);
            json.WriteNumber("spritesSkipped", this.SpritesSkipped);
            json.WriteNumber("figuresDrawn", this.FiguresDrawn);
            json.WriteNumber("glyphsDrawn", this.GlyphsDrawn);
            json.WriteNumber("glyphsPending", this.GlyphsPending);
            json.WriteBoolean("developmentTools", this.DevelopmentTools);
            json.WriteNumber("toolsQuadsDrawn", this.ToolsDrawn.Quads);
            json.WriteNumber("toolsGlyphsDrawn", this.ToolsDrawn.Glyphs);
            json.WriteString("tunablesListed", this.TunablesListed);
            json.WriteNumber("packReloads", this.Reloads.Recorded);
            json.WriteString("contentKept", this.Reloads.WhyTheWorldKeptItsContent);

            // The engine's own report of what the saves came to on the presentation side, written raw: the
            // run neither reads it nor reshapes it, as it does nothing to the host's report below.
            json.WritePropertyName("presentationReloads");
            json.WriteRawValue(this.Reloads.Presentation ?? "null");
            json.WriteNumber("steadyFrames", this.SteadyFrames);
            WriteNumberOrNull(json, "steadyFrameBytes", this.SteadyFrameBytes);
            json.WriteString("gpuBackend", this.GpuBackend);
            json.WriteString("momentReport", this.MomentReport);
            WriteTheScrubbing(json, this.Scrubbing);

            // The host's report is already JSON: written raw, so the run neither reads it nor reshapes it.
            json.WritePropertyName("host");
            json.WriteRawValue(this.Host);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    // Where the playback of a scrubbing run stands, and JSON null for a run that scrubs nothing, so that
    // every run's report has the same keys and a reader asks one question to know whether it scrubbed.
    private static void WriteTheScrubbing(Utf8JsonWriter json, ScrubbedRecording? scrubbing)
    {
        json.WritePropertyName("scrubbing");
        if (scrubbing is not { } where)
        {
            json.WriteNullValue();
            return;
        }

        json.WriteStartObject();
        json.WriteString("recording", where.Recording);
        json.WriteNumber("tick", where.Tick);
        json.WriteNumber("lastTick", where.LastTick);
        json.WriteNumber("goingTo", where.GoingTo);
        json.WriteBoolean("jumping", where.Jumping);
        json.WriteString("stopped", where.Stopped);
        json.WriteNumber("stoppedAt", where.StoppedAt);
        json.WriteString("refusal", where.Refusal);
        json.WriteString("failure", where.Failure);
        json.WriteEndObject();
    }

    // A number a run may have none of, written as JSON null rather than left out, so every run's report has
    // the same keys and a reader never has to ask whether one is missing or was null.
    private static void WriteNumberOrNull(Utf8JsonWriter json, string name, long? value)
    {
        if (value is { } number)
        {
            json.WriteNumber(name, number);
        }
        else
        {
            json.WriteNull(name);
        }
    }
}
