// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The pack the <c>sound-frame</c> scenario streams its music track out of: a manifest, one music def and
/// one sound file, written to a folder of the load's own. Generated rather than committed so no sound file
/// travels in the repository for a measurement, and read through the layered lookup a mod's pack goes
/// through, so the scenario measures the mixer a game really ships (work/engine-audio/progress.md, T8).
/// </summary>
internal static class SoundFramePack
{
    /// <summary>The pack's ID, which its one def's ID is namespaced by.</summary>
    public const string PackId = "economicon-bench-sound";

    /// <summary>The music def the scenario plays, by the ID a game would name it with.</summary>
    public const string TrackId = PackId + ":theme";

    /// <summary>Every game version, as a manifest's range reads.</summary>
    private const string EveryGameVersion = "(,)";

    // A second of sound at the mixer's rate, which is far more than a block: the track loops, so what the
    // decoder reads during a pass is this file over and over.
    private const int TrackFrames = 48_000;

    // 16-bit PCM in one channel, which is what the engine's WAVE reader takes beside 32-bit float, and the
    // smallest file that still makes the decoder convert every frame it reads.
    private const ushort Pcm = 1;
    private const ushort Channels = 1;
    private const ushort Bits = 16;
    private const int HeaderBytes = 44;

    // A ramp rather than silence, so the samples the mixer adds up are not all zero: a mix of zeros would be
    // the same work on this CPU, but a file of them reads as a mistake to whoever opens it.
    private const short RampStep = 64;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The pack's files, each at its path under the pack's own folder.</summary>
    public static ImmutableArray<(string Path, byte[] Bytes)> Files() =>
    [
        (PackManifest.FileName, Manifest()),
        (Path.Combine("defs", "audio.json"), Defs()),
        (Path.Combine("audio", PackId, "theme.wav"), Track()),
    ];

    // The manifest: a modder's own, the three required fields and nothing else.
    private static byte[] Manifest() =>
        Utf8.GetBytes(
            $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
                + $"  \"gameVersions\": \"{EveryGameVersion}\"\n}}\n");

    // One looping music def on the engine's own music bus, which the pack set's first pack declares.
    private static byte[] Defs() =>
        Utf8.GetBytes(
            $"[\n  {{ \"type\": \"engine:music\", \"id\": \"{TrackId}\", \"file\": \"theme.wav\",\n"
                + "    \"volume\": 1, \"loops\": true }\n]\n");

    private static byte[] Track()
    {
        var samples = TrackFrames * Channels * (Bits / 8);
        var file = new byte[HeaderBytes + samples];
        var at = file.AsSpan();
        "RIFF"u8.CopyTo(at);
        BinaryPrimitives.WriteInt32LittleEndian(at[4..], file.Length - 8);
        "WAVEfmt "u8.CopyTo(at[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(at[16..], 16);
        BinaryPrimitives.WriteUInt16LittleEndian(at[20..], Pcm);
        BinaryPrimitives.WriteUInt16LittleEndian(at[22..], Channels);
        BinaryPrimitives.WriteInt32LittleEndian(at[24..], Audio.Mixer.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(at[28..], Audio.Mixer.SampleRate * Channels * (Bits / 8));
        BinaryPrimitives.WriteUInt16LittleEndian(at[32..], Channels * (Bits / 8));
        BinaryPrimitives.WriteUInt16LittleEndian(at[34..], Bits);
        "data"u8.CopyTo(at[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(at[40..], samples);
        for (var frame = 0; frame < TrackFrames; frame++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(
                at[(HeaderBytes + (frame * 2))..], (short)(frame * RampStep % short.MaxValue));
        }

        return file;
    }
}
