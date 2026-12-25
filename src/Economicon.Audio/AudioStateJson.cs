// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Audio;

/// <summary>
/// Writes what a <see cref="Mixer"/> is playing as one compact line of JSON, for the control API, a frame
/// report or an agent with no window and nobody listening (.claude/rules/visibility.md). It is written when
/// it is asked for and never while sound is being mixed: mixing allocates nothing, and serializing allocates.
/// </summary>
public static class AudioStateJson
{
    /// <summary>
    /// Writes the mixer's voices, its buses and a page of the sounds it refused.
    /// </summary>
    /// <param name="mixer">The mixer to read, on the thread that owns it.</param>
    /// <param name="device">
    /// The device the mix is going out of, or null for a mixer nobody is playing: with one, the line carries
    /// what the device has played and whether it ever ran dry (work/engine-audio/progress.md, T7).
    /// </param>
    /// <param name="output">Where the line goes.</param>
    /// <param name="from">
    /// Which refusal of the run the page starts at, counted from the first the mixer ever had. Earlier than
    /// the oldest it still holds starts at that one instead, which is what the answer's own <c>from</c> says.
    /// </param>
    /// <param name="limit">How many refusals the page holds at most.</param>
    public static void Write(Mixer mixer, SoundDevice? device, Stream output, long from, int limit)
    {
        ArgumentNullException.ThrowIfNull(mixer);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ArgumentOutOfRangeException.ThrowIfNegative(limit);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("voiceLimit"u8, mixer.VoiceLimit);
        writer.WriteNumber("musicVoices"u8, Mixer.MusicVoices);
        WriteTheDevice(writer, device);
        WriteTheStarved(writer, mixer);
        WriteThePlaying(writer, mixer);
        WriteTheBuses(writer, mixer.Buses);
        WriteTheRefused(writer, mixer, from, limit);
        writer.WriteEndObject();
    }

    // The device the samples are going out of: whether one is playing at all, how much it has played, how
    // many blocks the frame thread has mixed for it and whether it was ever left with nothing (goal.md, *No
    // device is not a failure*). Nothing at all for a mixer no device is playing, which is what a test renders.
    private static void WriteTheDevice(Utf8JsonWriter writer, SoundDevice? device)
    {
        if (device is null)
        {
            return;
        }

        writer.WriteStartObject("device"u8);
        writer.WriteBoolean("playing"u8, device.Playing);
        writer.WriteNumber("played"u8, device.Played);
        writer.WriteNumber("ahead"u8, device.Ahead);
        writer.WriteNumber("blocks"u8, device.BlocksMixed);
        writer.WriteNumber("underruns"u8, device.Underruns);
        writer.WriteNumber("underrunFrames"u8, device.UnderrunFrames);
        writer.WriteEndObject();
    }

    // What the mixer played as silence because a track's decoder was behind: how many stretches of it there
    // were, and how many frames they came to in all. Zero and zero is what a run with no hitch reads.
    private static void WriteTheStarved(Utf8JsonWriter writer, Mixer mixer)
    {
        writer.WriteStartObject("starved"u8);
        writer.WriteNumber("times"u8, mixer.Starvations);
        writer.WriteNumber("frames"u8, mixer.StarvedFrames);
        writer.WriteEndObject();
    }

    // The sentence a refusal's cause reads as. A switch and not a table, because a static field is not the
    // engine's to keep in a presentation assembly (Economicon.Quality.Tests, PresentationArchitectureTests).
    private static string Named(SoundRefused cause) => cause switch
    {
        SoundRefused.VoiceLimit => "voice-limit",
        SoundRefused.UnknownSound => "unknown-sound",
        SoundRefused.Unplayable => "unplayable",
        SoundRefused.DecoderStarved => "decoder-starved",
        _ => throw new ArgumentOutOfRangeException(nameof(cause), cause, "No such reason for refusing a sound."),
    };

    // Every voice in play, bounded by the mixer's own voice limit: there is never more of this than a game
    // asked to be able to hear at once.
    private static void WriteThePlaying(Utf8JsonWriter writer, Mixer mixer)
    {
        writer.WriteStartArray("playing"u8);
        for (var at = 0; at < mixer.Playing; at++)
        {
            var playing = mixer.PlayingAt(at);
            writer.WriteStartObject();
            writer.WriteNumber("voice"u8, playing.Voice.Number);
            writer.WriteString("sound"u8, playing.Sound.ToString());
            writer.WriteString("bus"u8, BusNamed(mixer.Buses, playing.Bus));
            writer.WriteNumber("volume"u8, playing.Volume);
            writer.WriteNumber("pitch"u8, playing.Pitch);
            writer.WriteBoolean("loops"u8, playing.Loops);
            writer.WriteBoolean("streams"u8, playing.Streams);
            writer.WriteBoolean("starving"u8, playing.Starving);
            writer.WriteNumber("ahead"u8, playing.Ahead);

            // What the voice really comes to: its own volume under every volume and mute above it. This is
            // the number that answers why a sound a game started cannot be heard.
            writer.WriteNumber("heardAt"u8, playing.Volume * mixer.Buses.GainOf(playing.Bus));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // Null for a voice on no bus at all, which is what a mixer with no content loaded plays a sound under.
    private static string? BusNamed(Buses buses, Bus bus) => bus.Exists ? buses.IdOf(bus).ToString() : null;

    // Every bus of the load, from the root down, bounded by the packs: a game's own mixer tree is small and
    // a player's volume screen reads all of it.
    private static void WriteTheBuses(Utf8JsonWriter writer, Buses buses)
    {
        writer.WriteStartArray("buses"u8);
        for (var at = 0; at < buses.Count; at++)
        {
            var bus = buses.BusAt(at);
            writer.WriteStartObject();
            writer.WriteString("id"u8, buses.IdOf(bus).ToString());
            writer.WriteNumber("volume"u8, buses.VolumeOf(bus));
            writer.WriteBoolean("muted"u8, buses.IsMuted(bus));
            writer.WriteNumber("gain"u8, buses.GainOf(bus));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // How many sounds the run has turned away in all, which of them this page starts at, the page itself and
    // which refusal the next page starts at: the shape every bounded answer of this engine has.
    private static void WriteTheRefused(Utf8JsonWriter writer, Mixer mixer, long from, int limit)
    {
        var start = (int)Math.Max(0, Math.Min(from, mixer.Refusals) - mixer.OldestRefusalHeld);
        var shown = Math.Min(limit, mixer.RefusalsHeld - start);

        writer.WriteStartObject("refused"u8);
        writer.WriteNumber("total"u8, mixer.Refusals);
        writer.WriteNumber("from"u8, mixer.OldestRefusalHeld + start);
        writer.WriteStartArray("refusals"u8);
        for (var at = start; at < start + shown; at++)
        {
            var refusal = mixer.RefusalAt(at);
            writer.WriteStartObject();
            writer.WriteString("cause"u8, Named(refusal.Cause));
            writer.WriteString("sound"u8, refusal.Sound.ToString());
            writer.WriteString("reason"u8, refusal.Reason);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        var next = mixer.OldestRefusalHeld + start + shown;
        if (next < mixer.Refusals)
        {
            writer.WriteNumber("next"u8, next);
        }
        else
        {
            writer.WriteNull("next"u8);
        }

        writer.WriteEndObject();
    }
}
