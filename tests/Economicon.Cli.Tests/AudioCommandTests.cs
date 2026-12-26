// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ audio</c>: the verb an agent hears a run by. It loads a pack set's buses and sounds through the
/// API a game uses, plays what it was told to and says what is playing, on which bus, at what volume, and
/// what was turned away - with no window, no device and nobody listening
/// (work/engine-audio/progress.md, T4).
/// </summary>
// --device opens an App, and SDL's state is process-wide with one App at a time, so this fixture never runs
// beside another.
[NonParallelizable]
internal sealed class AudioCommandTests
{
    private const string Thunder = "sounds:thunder";
    private const string Rain = "sounds:rain";
    private const string Theme = "sounds:theme";
    private const string Battle = "sounds:battle";
    private const string Master = "economicon.audio:master";
    private const string Music = "economicon.audio:music";
    private const string Effects = "economicon.audio:effects";

    /// <summary>SDL's backend that takes samples at a real device's pace and plays none.</summary>
    private const string Silent = "dummy";

    // A tenth of a second: several of a device's own asks, and well inside the fast tier's second.
    private const int FramesToHearCount = 4_800;
    private const string FramesToHear = "4800";

    // The silent device takes samples in real time, so a machine that stops this program for a few hundredths of
    // a second leaves a gap in the sound (a three-core macOS runner, run 51842444397). A run that falls behind the
    // device by itself does so every time, so one run with no gap tells the two apart.
    private const int MostRuns = 5;

    private static string TheEnginesAudioPack =>
        Path.Combine(AppContext.BaseDirectory, "packs", "economicon.audio");

    [Test]
    public void Audio_WithTwoSoundsPlaying_NamesEachWithItsSoundBusVolumePitchAndLooping()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var playing = Ran(["--play", Thunder, "--play", Rain], pack).Report.GetProperty("playing");

        Assert.Multiple(() =>
        {
            Assert.That(playing.GetArrayLength(), Is.EqualTo(2));
            Assert.That(playing[0].GetProperty("sound").GetString(), Is.EqualTo(Thunder));
            Assert.That(playing[0].GetProperty("bus").GetString(), Is.EqualTo(Effects), "the default bus");
            Assert.That(playing[0].GetProperty("volume").GetSingle(), Is.EqualTo(0.8f));
            Assert.That(playing[0].GetProperty("pitch").GetSingle(), Is.EqualTo(1f));
            Assert.That(playing[0].GetProperty("loops").GetBoolean(), Is.False);
            Assert.That(playing[1].GetProperty("sound").GetString(), Is.EqualTo(Rain));
            Assert.That(playing[1].GetProperty("bus").GetString(), Is.EqualTo(Music));
            Assert.That(playing[1].GetProperty("loops").GetBoolean(), Is.True);
        });
    }

    [Test]
    public void Audio_WithAMusicTrackPlaying_NamesItAsOneThatStreamsOnTheMusicBus()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var answer = Ran(["--music", Theme, "--render", "4096"], pack).Report;

        var playing = answer.GetProperty("playing");
        Assert.Multiple(() =>
        {
            Assert.That(playing.GetArrayLength(), Is.EqualTo(1));
            Assert.That(playing[0].GetProperty("sound").GetString(), Is.EqualTo(Theme));
            Assert.That(playing[0].GetProperty("bus").GetString(), Is.EqualTo(Music), "the default bus for music");
            Assert.That(playing[0].GetProperty("volume").GetSingle(), Is.EqualTo(0.6f));
            Assert.That(playing[0].GetProperty("loops").GetBoolean(), Is.True);
            Assert.That(playing[0].GetProperty("streams").GetBoolean(), Is.True);
            Assert.That(playing[0].GetProperty("ahead").GetInt32(), Is.GreaterThanOrEqualTo(0));
            Assert.That(answer.GetProperty("musicVoices").GetInt32(), Is.GreaterThan(0));
            Assert.That(answer.GetProperty("starved").GetProperty("times").GetInt64(), Is.GreaterThanOrEqualTo(0));
        });
    }

    [Test]
    public void Audio_WithASecondMusicTrackNamed_CrossFadesFromTheFirstSoBothArePlaying()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var playing = Ran(["--music", Theme, "--music", Battle], pack).Report.GetProperty("playing");

        Assert.Multiple(() =>
        {
            Assert.That(playing.GetArrayLength(), Is.EqualTo(2), "both tracks run for the length of the fade");
            Assert.That(playing[0].GetProperty("sound").GetString(), Is.EqualTo(Theme));
            Assert.That(playing[1].GetProperty("sound").GetString(), Is.EqualTo(Battle));
            Assert.That(playing[1].GetProperty("streams").GetBoolean(), Is.True);
        });
    }

    [Test]
    public void Audio_PlayingAMusicTrackNoPackHolds_SaysSoAmongWhatWasRefused()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var refused = Ran(["--music", "sounds:nothing"], pack).Report.GetProperty("refused");

        Assert.Multiple(() =>
        {
            Assert.That(refused.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(refused.GetProperty("refusals")[0].GetProperty("cause").GetString(), Is.EqualTo("unknown-sound"));
        });
    }

    [Test]
    public void Audio_OverThePacksBuses_NamesEachWithItsVolumeAndMute()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var buses = Ran([], pack).Report.GetProperty("buses");

        Assert.Multiple(() =>
        {
            Assert.That(
                buses.EnumerateArray().Select(bus => bus.GetProperty("id").GetString()),
                Is.EquivalentTo(new[] { Master, Music, Effects }));
            Assert.That(buses[0].GetProperty("volume").GetSingle(), Is.EqualTo(1f));
            Assert.That(buses[0].GetProperty("muted").GetBoolean(), Is.False);
        });
    }

    [Test]
    public void Audio_PlayingASoundNoPackHolds_SaysSoAmongWhatWasRefused()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var refused = Ran(["--play", "sounds:nothing"], pack).Report.GetProperty("refused");

        Assert.Multiple(() =>
        {
            Assert.That(refused.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(refused.GetProperty("refusals")[0].GetProperty("cause").GetString(),
                Is.EqualTo("unknown-sound"));
            Assert.That(refused.GetProperty("refusals")[0].GetProperty("sound").GetString(),
                Is.EqualTo("sounds:nothing"));
        });
    }

    [Test]
    public void Audio_PlayingMoreSoundsThanTheVoiceLimit_SaysWhichVoiceGaveWay()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var answer = Ran(["--voices", "1", "--play", Thunder, "--play", Rain], pack).Report;

        Assert.Multiple(() =>
        {
            Assert.That(answer.GetProperty("voiceLimit").GetInt32(), Is.EqualTo(1));
            Assert.That(answer.GetProperty("playing").GetArrayLength(), Is.EqualTo(1));
            var refusal = answer.GetProperty("refused").GetProperty("refusals")[0];
            Assert.That(refusal.GetProperty("cause").GetString(), Is.EqualTo("voice-limit"));
            Assert.That(refusal.GetProperty("sound").GetString(), Is.EqualTo(Thunder));
        });
    }

    [Test]
    public void Audio_WithMoreRefusalsThanTheLimitAsked_AnswersThePageAndWhereTheNextStarts()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var refused = Ran(
            ["--limit", "1", "--play", "sounds:nothing", "--play", "sounds:nothing"], pack)
            .Report.GetProperty("refused");

        Assert.Multiple(() =>
        {
            Assert.That(refused.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(refused.GetProperty("refusals").GetArrayLength(), Is.EqualTo(1));
            Assert.That(refused.GetProperty("next").GetInt32(), Is.EqualTo(1));
        });
    }

    [Test]
    public void Audio_OverAPackWhoseSoundIsFaulted_PlaysNothingAndGivesTheFaultedExitCode()
    {
        using var packs = PackFolder.Create();
        var pack = packs.Pack(
            "sounds",
            PackFolder.Manifest("sounds"),
            ("defs/audio.json", $$"""
                [{"type":"engine:sound","id":"{{Thunder}}","file":"gone.wav","volume":1,"pitch":1,"loops":false}]
                """));

        var (exitCode, output, error) = RanRaw(["--play", Thunder], [pack]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ExitCode.ContentFaults));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain("econ content validate"));
        });
    }

    [Test]
    public void Audio_WithNoPackNamed_IsAUsageErrorNamingTheVerbsOwnUsage()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["audio", "--json"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ExitCode.UsageError));
            Assert.That(output.ToString(), Is.Empty);
            Assert.That(error.ToString(), Does.Contain(Verbs.Audio.Usage));
        });
    }

    [Test]
    public void Audio_AsText_PrintsTheVoicesTheBusesAndWhatWasRefused()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var (_, output, _) = RanRaw(["--play", Thunder, "--play", "sounds:nothing"], [pack], asJson: false);

        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("1 voice of 64"));
            Assert.That(output, Does.Contain($"{Thunder} on {Effects} volume 0.8"));
            Assert.That(output, Does.Contain("3 buses"));
            Assert.That(output, Does.Contain("1 sound refused"));
            Assert.That(output, Does.Contain("sounds:nothing"));
        });
    }

    [Test]
    public void Audio_OnASilentDevice_PlaysTheMixThroughItAndSaysWhatItPlayed()
    {
        // SDL's dummy backend takes samples at a real device's pace and plays none, so this watches a real
        // device work without making a sound on the machine it runs on (work/engine-audio/progress.md, T7).
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var device = PlayedOnTheSilentDevice(pack);
        for (var run = 1; run < MostRuns && device.GetProperty("underruns").GetInt64() > 0; run++)
        {
            device = PlayedOnTheSilentDevice(pack);
        }

        Assert.Multiple(() =>
        {
            Assert.That(device.GetProperty("playing").GetBoolean(), Is.True, "no device was opened");
            Assert.That(
                device.GetProperty("played").GetInt64(),
                Is.AtLeast(FramesToHearCount),
                "the device never took the frames asked for");
            Assert.That(
                device.GetProperty("blocks").GetInt64(),
                Is.Positive,
                "the run mixed no block for the device to take");
            Assert.That(device.GetProperty("underruns").GetInt64(), Is.Zero, "the frame fell behind the device");
        });
    }

    [Test]
    public void Audio_WithNoDeviceAsked_SaysNothingOfOneAtAllAndOpensNone()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs);

        var answer = Ran(["--play", Thunder], pack).Report;

        Assert.That(answer.TryGetProperty("device", out _), Is.False);
    }

    private static JsonElement PlayedOnTheSilentDevice(string pack) =>
        Ran(["--play", Rain, "--device", Silent, "--render", FramesToHear], pack).Report.GetProperty("device");

    private static (int ExitCode, JsonElement Report) Ran(string[] options, params string[] packs)
    {
        var (exitCode, output, _) = RanRaw(options, packs);
        Assert.That(exitCode, Is.EqualTo(ExitCode.Ok), output);
        return (exitCode, JsonDocument.Parse(output).RootElement.Clone());
    }

    private static (int ExitCode, string Output, string Error) RanRaw(
        string[] options, string[] packs, bool asJson = true)
    {
        string[] arguments =
            ["audio", TheEnginesAudioPack, .. packs, .. options, .. asJson ? new[] { "--json" } : []];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        TestContext.Out.WriteLine(error.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }

    // A pack holding two playable sounds: one on the bus a sound that names none plays on, one on the music
    // bus and looping, each with a real WAVE file of its own.
    private static string SoundsPack(PackFolder packs)
    {
        var pack = packs.Pack(
            "sounds",
            PackFolder.Manifest("sounds"),
            ("defs/audio.json", $$"""
                [
                  {"type":"engine:sound","id":"{{Thunder}}","file":"thunder.wav","volume":0.8,"pitch":1,"loops":false},
                  {"type":"engine:sound","id":"{{Rain}}","file":"rain.wav","volume":0.5,"pitch":1,"loops":true,"bus":"{{Music}}"},
                  {"type":"engine:music","id":"{{Theme}}","file":"theme.wav","volume":0.6,"loops":true},
                  {"type":"engine:music","id":"{{Battle}}","file":"battle.wav","volume":1,"loops":true}
                ]
                """));
        var folder = Path.Combine(pack, "audio", "sounds");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "thunder.wav"), WaveBytes());
        File.WriteAllBytes(Path.Combine(folder, "rain.wav"), WaveBytes());
        File.WriteAllBytes(Path.Combine(folder, "theme.wav"), TrackBytes());
        File.WriteAllBytes(Path.Combine(folder, "battle.wav"), TrackBytes());
        return pack;
    }

    // A WAVE file long enough to be music: a second of it at the mixer's own rate, so a track read as it
    // plays has something to read.
    private static byte[] TrackBytes()
    {
        const int frames = 48_000;
        var samples = new byte[frames * 2 * sizeof(short)];
        for (var frame = 0; frame < frames; frame++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(
                samples.AsSpan(frame * 4), (short)(frame % short.MaxValue));
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(
                samples.AsSpan((frame * 4) + 2), (short)-(frame % short.MaxValue));
        }

        return WaveOf(samples);
    }

    // A WAVE file the engine reads: two stereo frames of 16-bit samples at the mixer's own rate.
    private static byte[] WaveBytes() => WaveOf(new byte[2 * 2 * sizeof(short)]);

    // The samples wrapped in the WAVE header the engine reads: 16-bit stereo at the mixer's own rate.
    private static byte[] WaveOf(byte[] samples)
    {
        const int channels = 2;
        const int rate = 48_000;
        using var written = new MemoryStream();
        using var writer = new BinaryWriter(written);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples.Length);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(rate);
        writer.Write(rate * channels * sizeof(short));
        writer.Write((short)(channels * sizeof(short)));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples.Length);
        writer.Write(samples);
        writer.Flush();
        return written.ToArray();
    }
}
