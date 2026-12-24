// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// The line an agent reads to hear what a run is playing without a window and without listening: every voice
/// with its sound, bus, volume, pitch and looping, every bus with its volume, mute and the gain it comes to,
/// and the sounds that were refused with the reason, bounded (work/engine-audio/progress.md, T4).
/// </summary>
internal sealed class AudioStateJsonTests
{
    private const int VoiceLimit = 4;

    private static readonly TimeSpan DecodingPatience = TimeSpan.FromSeconds(10);

    private const string Master = "economicon.audio:master";
    private const string Effects = "economicon.audio:effects";
    private const string Music = "economicon.audio:music";

    private const string ThunderFile = "audio/base/thunder.wav";

    private static readonly NamespacedId Thunder = new("base:thunder");
    private static readonly NamespacedId Rain = new("base:rain");

    // Two stereo frames, long enough to still be playing after nothing has been rendered.
    private static readonly short[] TwoFrames = [0, 0, 4_096, 4_096];

    private AudioPacks _packs = null!;
    private PackSet? _opened;

    [SetUp]
    public void WriteThePacks() => _packs = new AudioPacks();

    [TearDown]
    public void RemoveThePacks()
    {
        _opened?.Dispose();
        _opened = null;
        _packs.Dispose();
    }

    [Test]
    public void Write_WithOneSoundPlaying_NamesItsSoundBusVolumePitchAndLooping()
    {
        var mixer = WithTheDef(AudioDefs.Sound(Thunder.ToString(), "thunder.wav", volume: "0.5", pitch: "2", loops: "true", bus: Music));
        var sounds = new PackSounds(_opened!.Lookup, mixer);
        Load(sounds);
        sounds.Play(Thunder);

        var playing = Written(mixer).GetProperty("playing");

        Assert.Multiple(() =>
        {
            Assert.That(playing.GetArrayLength(), Is.EqualTo(1));
            Assert.That(playing[0].GetProperty("voice").GetInt64(), Is.EqualTo(1));
            Assert.That(playing[0].GetProperty("sound").GetString(), Is.EqualTo(Thunder.ToString()));
            Assert.That(playing[0].GetProperty("bus").GetString(), Is.EqualTo(Music));
            Assert.That(playing[0].GetProperty("volume").GetSingle(), Is.EqualTo(0.5f));
            Assert.That(playing[0].GetProperty("pitch").GetSingle(), Is.EqualTo(2f));
            Assert.That(playing[0].GetProperty("loops").GetBoolean(), Is.True);
        });
    }

    [Test]
    public void Write_WithTheBusAboveAVoiceTurnedDown_SaysWhatTheVoiceIsReallyHeardAt()
    {
        var mixer = WithTheDef(AudioDefs.Sound(Thunder.ToString(), "thunder.wav", volume: "0.5", bus: Music));
        var sounds = new PackSounds(_opened!.Lookup, mixer);
        Load(sounds);
        mixer.Buses.SetVolume(mixer.Buses.Find(new NamespacedId(Master)), 0.5f);
        sounds.Play(Thunder);

        var heard = Written(mixer).GetProperty("playing")[0].GetProperty("heardAt").GetSingle();

        Assert.That(heard, Is.EqualTo(0.25f), "the voice's own half, under a master at half");
    }

    [Test]
    public void Write_OfTheEnginesOwnBuses_NamesEachWithItsVolumeMuteAndGain()
    {
        var mixer = WithTheDef(AudioDefs.Sound(Thunder.ToString(), "thunder.wav"));
        Load(new PackSounds(_opened!.Lookup, mixer));
        mixer.Buses.SetMuted(mixer.Buses.Find(new NamespacedId(Music)), muted: true);

        var buses = Written(mixer).GetProperty("buses");

        Assert.Multiple(() =>
        {
            Assert.That(buses.GetArrayLength(), Is.EqualTo(3));
            Assert.That(
                buses.EnumerateArray().Select(bus => bus.GetProperty("id").GetString()),
                Is.EquivalentTo(new[] { Master, Music, Effects }));
            var music = buses.EnumerateArray()
                .First(bus => string.Equals(bus.GetProperty("id").GetString(), Music, StringComparison.Ordinal));
            Assert.That(music.GetProperty("volume").GetSingle(), Is.EqualTo(1f));
            Assert.That(music.GetProperty("muted").GetBoolean(), Is.True);
            Assert.That(music.GetProperty("gain").GetSingle(), Is.Zero, "a muted bus plays nothing");
        });
    }

    [Test]
    public void Write_AfterAPlayOfAnUnknownSound_SaysWhatWasAskedForAndWhy()
    {
        var mixer = WithTheDef(AudioDefs.Sound(Thunder.ToString(), "thunder.wav"));
        var sounds = new PackSounds(_opened!.Lookup, mixer);
        Load(sounds);

        sounds.Play(Rain);

        var refused = Written(mixer).GetProperty("refused");
        Assert.Multiple(() =>
        {
            Assert.That(refused.GetProperty("total").GetInt64(), Is.EqualTo(1));
            Assert.That(refused.GetProperty("from").GetInt64(), Is.Zero);
            Assert.That(refused.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null));
            var one = refused.GetProperty("refusals")[0];
            Assert.That(one.GetProperty("cause").GetString(), Is.EqualTo("unknown-sound"));
            Assert.That(one.GetProperty("sound").GetString(), Is.EqualTo(Rain.ToString()));
            Assert.That(one.GetProperty("reason").GetString(), Does.Contain("No pack"));
        });
    }

    [Test]
    public void Write_AfterAVoiceGaveWayToTheLimit_SaysSoWithTheSoundThatGaveWay()
    {
        var mixer = WithTheDef(AudioDefs.Sound(Thunder.ToString(), "thunder.wav", loops: "true"), voiceLimit: 1);
        var sounds = new PackSounds(_opened!.Lookup, mixer);
        Load(sounds);

        sounds.Play(Thunder);
        sounds.Play(Thunder);

        var one = Written(mixer).GetProperty("refused").GetProperty("refusals")[0];
        Assert.Multiple(() =>
        {
            Assert.That(one.GetProperty("cause").GetString(), Is.EqualTo("voice-limit"));
            Assert.That(one.GetProperty("sound").GetString(), Is.EqualTo(Thunder.ToString()));
        });
    }

    [Test]
    public void Write_AfterASoundWhoseFileCouldNotBeRead_SaysSoWithThePackAndFileInTheReason()
    {
        _packs.Write("base", AudioDefs.File(AudioDefs.Sound(Thunder.ToString(), "thunder.wav")));
        _opened = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        Load(new PackSounds(_opened.Lookup, mixer));

        var one = Written(mixer).GetProperty("refused").GetProperty("refusals")[0];
        Assert.Multiple(() =>
        {
            Assert.That(one.GetProperty("cause").GetString(), Is.EqualTo("unplayable"));
            Assert.That(one.GetProperty("sound").GetString(), Is.EqualTo(Thunder.ToString()));
            Assert.That(one.GetProperty("reason").GetString(), Does.Contain(ThunderFile));
        });
    }

    [Test]
    public void Write_WithMoreRefusalsThanTheLimitAsked_AnswersThePageAndWhereTheNextStarts()
    {
        var mixer = WithTheDef(AudioDefs.Sound(Thunder.ToString(), "thunder.wav"));
        var sounds = new PackSounds(_opened!.Lookup, mixer);
        Load(sounds);
        sounds.Play(Rain);
        sounds.Play(Rain);
        sounds.Play(Rain);

        var refused = Written(mixer, from: 1, limit: 1).GetProperty("refused");

        Assert.Multiple(() =>
        {
            Assert.That(refused.GetProperty("total").GetInt64(), Is.EqualTo(3));
            Assert.That(refused.GetProperty("from").GetInt64(), Is.EqualTo(1));
            Assert.That(refused.GetProperty("refusals").GetArrayLength(), Is.EqualTo(1));
            Assert.That(refused.GetProperty("next").GetInt64(), Is.EqualTo(2));
        });
    }

    [Test]
    public void Write_OfAMixerWithNothingLoaded_IsAnEmptyViewRatherThanNoAnswer()
    {
        var mixer = new Mixer(VoiceLimit);

        var written = Written(mixer);

        Assert.Multiple(() =>
        {
            Assert.That(written.GetProperty("playing").GetArrayLength(), Is.Zero);
            Assert.That(written.GetProperty("buses").GetArrayLength(), Is.Zero);
            Assert.That(written.GetProperty("refused").GetProperty("total").GetInt64(), Is.Zero);
            Assert.That(written.GetProperty("voiceLimit").GetInt32(), Is.EqualTo(VoiceLimit));
        });
    }

    [Test]
    public void Write_WithAMusicTrackPlaying_SaysItStreamsHowFarAheadAndWhatWasStarved()
    {
        var mixer = new Mixer(VoiceLimit);
        using var track = LoopingTrack();
        mixer.PlayMusic(track, mixer.Buses.Find(new NamespacedId(Music)), volume: 0.5f);
        Assert.That(
            SpinWait.SpinUntil(() => track.Ahead > 0, DecodingPatience),
            Is.True,
            "the decoder gave no frames in time");

        var written = Written(mixer);

        var playing = written.GetProperty("playing")[0];
        Assert.Multiple(() =>
        {
            Assert.That(playing.GetProperty("streams").GetBoolean(), Is.True);
            Assert.That(playing.GetProperty("starving").GetBoolean(), Is.False);
            Assert.That(playing.GetProperty("ahead").GetInt32(), Is.GreaterThan(0));
            Assert.That(playing.GetProperty("loops").GetBoolean(), Is.True);
            Assert.That(playing.GetProperty("pitch").GetSingle(), Is.EqualTo(1f), "a track plays at its own rate");
            Assert.That(written.GetProperty("musicVoices").GetInt32(), Is.EqualTo(Mixer.MusicVoices));
            Assert.That(written.GetProperty("starved").GetProperty("times").GetInt64(), Is.Zero);
            Assert.That(written.GetProperty("starved").GetProperty("frames").GetInt64(), Is.Zero);
        });
    }

    // The committed sound as a looping track, so what the line says of a music voice can be read.
    private static MusicTrack LoopingTrack()
    {
        var open = OggVorbisBlocks.Open(Fixture.Open("chime.ogg"));
        Assert.That(open.Refusal, Is.Null, "expected the track to open but it was refused");
        return MusicTrack.Of(Thunder, open.Blocks!, loops: true);
    }

    private static JsonElement Written(Mixer mixer, int from = 0, int limit = Mixer.RefusalsRemembered)
    {
        using var line = new MemoryStream();
        AudioStateJson.Write(mixer, device: null, line, from, limit);
        var text = Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    // The pack set written for this test, loaded into the mixer through the one check the audio content has.
    private void Load(PackSounds sounds) =>
        ContentLoad.Of(
            _opened!,
            ModuleDefTypes.Of(new SoundModule()),
            new RuleValueCatalogue([]),
            sounds.Load);

    // A mixer with the engine's own buses and the def given, read off disk as any mod's pack is. The sound's
    // file is written too, so only the test that leaves it out gets a sound the load cannot play.
    private Mixer WithTheDef(string def, int voiceLimit = VoiceLimit)
    {
        _packs.Write("base", AudioDefs.File(def), (ThunderFile, WaveFile.Stereo(TwoFrames)));
        _opened = _packs.OpenBesideTheEnginesOwn("base");
        return new Mixer(voiceLimit);
    }
}
