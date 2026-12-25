// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Audio;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The load the <c>sound-frame</c> scenario measures: the frame thread's share of sound, with the 64 sounds
/// and the one music track of the goal's budget all playing at once. One measured tick mixes one block of
/// <see cref="SoundDevice.BlockFrames"/> frames, which is 10.7 ms of sound at the mixer's rate and so rather
/// more than a frame of a game at 144 fps mixes (goal.md of engine-audio, *Performance*: 64 sounds and one
/// music track, frame thread's share).
/// </summary>
/// <remarks>
/// No device is opened, on any machine: a device takes its samples in real time, so a pass asking for
/// thousands of frames back to back would find the handover full and mix almost nothing
/// (work/engine-audio/progress.md, T8). What a device costs beyond this is the copy its own thread makes,
/// which <c>MixerAllocationTests</c> measures, and the ring indices <see cref="SoundDevice.Pump"/> compares.
/// </remarks>
internal sealed class SoundFrameLoad : IDisposable
{
    /// <summary>The sounds of the goal's budget, all playing at once.</summary>
    public const int Sounds = 64;

    /// <summary>The music tracks of the goal's budget, streamed and decoded ahead as it plays.</summary>
    public const int MusicTracks = 1;

    /// <summary>The scenario's own folder under the machine's temporary folder, which it writes its pack to.</summary>
    public const string FolderPrefix = "economicon-bench-sound-frame";

    private const float FullVolume = 1f;
    private const float OwnPitch = 1f;

    // A sound long enough that no voice of the pass ever plays out: the mixer holds it whole, so its length
    // costs the heap once and nothing per tick.
    private const int HeldSoundFrames = Mixer.SampleRate * 8;

    private readonly PackSet _packs;
    private readonly Mixer _mixer;
    private readonly PackMusic _music;
    private readonly float[] _block = new float[SoundDevice.BlockFrames * Mixer.Channels];
    private readonly bool _wrotePack;

    /// <summary>
    /// Writes the pack, loads the buses and the track out of it and starts every voice. Nothing here is
    /// measured: a measured tick only mixes.
    /// </summary>
    /// <param name="folder">The folder the pack is written to, under the machine's temporary folder.</param>
    public SoundFrameLoad(string folder)
    {
        (Folder, _wrotePack) = BenchPackFixture.Written(folder, FolderPrefix, SoundFramePack.Files());
        _packs = PackSet.Open([TheEnginesAudioPack, Folder]);
        _mixer = new Mixer(Sounds + MusicTracks);
        var sounds = new PackSounds(_packs.Lookup, _mixer);
        _music = new PackMusic(_packs.Lookup, _mixer);
        var load = ContentLoad.Of(
            _packs,
            ModuleDefTypes.Of(new AudioDefsModule()),
            new RuleValueCatalogue([]),
            (defs, faults) =>
            {
                sounds.Load(defs, faults);
                _music.Load(defs, faults);
            });
        Faults =
        [
            .. _packs.Errors.Select(fault => fault.Message),
            .. load.Errors.Select(fault => fault.Message),
        ];

        // The sounds are samples the engine holds rather than a pack's file: what the mix costs is the same
        // whatever they hold, and one buffer keeps the pass's own memory small. They loop, so no voice plays
        // out however long a pass runs.
        var held = new Sound(new float[HeldSoundFrames * Mixer.Channels], Mixer.SampleRate);
        var bus = _mixer.Buses.Find(Buses.DefaultBus);
        for (var voice = 0; voice < Sounds; voice++)
        {
            _mixer.Play(held, bus, FullVolume, OwnPitch, loops: true);
        }

        _music.Play(new NamespacedId(SoundFramePack.TrackId));
    }

    /// <summary>The folder the scenario's pack was read from, for the report to name.</summary>
    public string Folder { get; }

    /// <summary>What the pack set and the content load had to say, empty when the load was clean.</summary>
    public string[] Faults { get; }

    /// <summary>One measured tick: the block of samples a frame hands its device, and nothing else.</summary>
    public void RunTick() => _mixer.Render(_block);

    /// <summary>
    /// What the pass really mixed, for an agent to read beside the times (.claude/rules/visibility.md): the
    /// voices still playing, the track among them, and whether the decoder ever fell behind the mixer, which
    /// is what would make a block cost less than a block of real music.
    /// </summary>
    public string Report()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteNumber("voices", _mixer.Playing);
            json.WriteNumber("music", _mixer.PlayingMusic);
            json.WriteNumber("blockFrames", SoundDevice.BlockFrames);
            json.WriteNumber("starvations", _mixer.Starvations);
            json.WriteNumber("starvedFrames", _mixer.StarvedFrames);
            json.WriteNumber("refusals", _mixer.Refusals);
            json.WriteBoolean("wrotePack", _wrotePack);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    public void Dispose()
    {
        // The tracks first: each holds its file open and is being decoded, and the packs those files came
        // from are closed under them.
        _music.Dispose();
        _packs.Dispose();
    }

    // The engine's own audio pack, which travels beside the binary, where a game puts it in its load order:
    // the buses the voices play under are read off disk exactly as a mod's are.
    private static string TheEnginesAudioPack =>
        Path.Combine(AppContext.BaseDirectory, "packs", "economicon.audio");
}
