// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;

namespace IdleGame.Presentation;

/// <summary>
/// What one run of the idle game drew, as the only thing a run writes: where it found its content, the packs
/// it loaded, the window it drew into, how many frames it drew and how far the world got. An agent reads it
/// to see the game ran without a window being opened (design principle 7), and the host's own frame report
/// comes with it whole.
/// </summary>
/// <param name="ContentRoot">The folder the run looked for its packs in.</param>
/// <param name="Packs">The packs it loaded, in load order.</param>
/// <param name="Seed">The world seed the run was given, which is what makes two runs play the same game.</param>
/// <param name="Width">How wide the window is, in pixels.</param>
/// <param name="Height">How tall the window is, in pixels.</param>
/// <param name="Visible">Whether the window was shown, which only a run asked for one is.</param>
/// <param name="Frames">How many frames the run drew, counted as the host counts its own.</param>
/// <param name="RequestedTicks">How many ticks of the game the line asked the run to play.</param>
/// <param name="Tick">The tick the world would run next, which says how far the game got.</param>
/// <param name="GpuBackend">The graphics API the frames were drawn with, or null without a renderer.</param>
/// <param name="Workshops">
/// What the last frame drew of the game's workshops: the picture and the material they were drawn with, how
/// many of each reached the GPU and in how many draw calls.
/// </param>
/// <param name="Readings">
/// What the game's screens were showing: the tick the numbers came from, the purse, how much content there
/// is to show, and what the price chart holds.
/// </param>
/// <param name="Screen">
/// What the run had on screen: which of the base pack's screens was on view, the look and wording it was
/// drawn in, and the whole widget tree, so an agent reads a screen without a window.
/// </param>
/// <param name="Saves">
/// What the run's saving came to: where the slots live, how often the game saves itself, how many saves
/// were written and what every slot holds.
/// </param>
/// <param name="Away">
/// What the run made of the time its saved game was put down for: the slot it carried on from, how long the
/// clock says it was away, and how far the catch-up got.
/// </param>
/// <param name="Host">
/// The host's own frame report as it wrote it: the frame counted, the publication ticks its views read, the
/// orders it refused and the pumped and response frames of injected input. Nested whole, so the run adds
/// nothing to it and nothing of it is lost.
/// </param>
public sealed record IdleGameReport(
    string ContentRoot,
    IReadOnlyList<string> Packs,
    int Seed,
    int Width,
    int Height,
    bool Visible,
    long Frames,
    long RequestedTicks,
    long Tick,
    string? GpuBackend,
    string Host,
    WorkshopsDrawn Workshops,
    ReadingsShown Readings,
    ScreenShown Screen,
    SavesShown Saves,
    TimeAwayShown Away)
{
    /// <summary>
    /// Every mod installed beside the program the run would not load, each a sentence naming where it was
    /// found and what was wrong with it. Empty for a run with no mods folder beside it, which is every build
    /// as it is downloaded; a mod that is here is one the player installed and the game is playing without.
    /// </summary>
    public IReadOnlyList<string> RefusedMods { get; init; } = [];

    /// <summary>
    /// Whether the run played the game it was asked for: it drew at least one frame and its world reached the
    /// tick the line asked for, so a run whose simulation never started, or that gave up waiting for it,
    /// cannot be read as a game that happened to do nothing.
    /// </summary>
    public bool Played => this.Frames > 0 && this.Tick >= this.RequestedTicks;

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
            json.WriteStartArray("refusedMods");
            foreach (var refused in this.RefusedMods)
            {
                json.WriteStringValue(refused);
            }

            json.WriteEndArray();
            json.WriteNumber("seed", this.Seed);
            json.WriteNumber("width", this.Width);
            json.WriteNumber("height", this.Height);
            json.WriteBoolean("visible", this.Visible);
            json.WriteNumber("frames", this.Frames);
            json.WriteNumber("requestedTicks", this.RequestedTicks);
            json.WriteNumber("tick", this.Tick);
            json.WriteString("gpuBackend", this.GpuBackend);
            json.WriteBoolean("played", this.Played);
            this.Workshops.Write(json, "workshops");
            this.Readings.Write(json, "readings");
            this.Screen.Write(json, "screen");
            this.Saves.Write(json, "saves");
            this.Away.Write(json, "timeAway");

            // The host's report is already JSON: written raw, so the run neither reads it nor reshapes it.
            json.WritePropertyName("host");
            json.WriteRawValue(this.Host);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }
}
