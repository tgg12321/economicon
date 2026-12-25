// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Audio;
using Economicon.Audio.Tests;
using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// Sound on a frame: a view plays a pack's sound in answer to the events a tick published and read back out
/// of an outbound buffer, the frame hands the mixer's samples to the device, and the frame report says what
/// the sound did (goal.md of engine-audio, *The simulation never knows*).
/// </summary>
public partial class GameHostTests
{
    private const int SoundVoiceLimit = 8;
    private const string PingFile = "audio/base/ping.wav";
    private const string DroneFile = "audio/base/drone.wav";
    private const string ThemeFile = "audio/base/theme.ogg";
    private const string EffectsBus = "economicon.audio:effects";

    // The 64 sounds and the music track of the goal's budget, all playing at once (goal.md, *Performance*).
    private const int GoalSounds = 64;
    private const int GoalMusicTracks = 1;

    // Enough measured frames that an allocation of a few bytes a frame cannot hide in the count, and few
    // enough that the fixture stays well inside the fast tier's second.
    private const int WarmedFrames = 16;
    private const int MeasuredFrames = 128;

    // The ticks the two runs of the hash comparison are compared over: every tick before this one, which is
    // the tick each run is held inside while its trail is read.
    private const int HashedTicks = 8;

    private static readonly NamespacedId Ping = new("base:ping");
    private static readonly NamespacedId Drone = new("base:drone");
    private static readonly NamespacedId Theme = new("base:theme");

    [Test]
    public void Sound_PlayedByAViewFromPublishedSimEvents_ShowsOneVoicePerEventInTheJsonView()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(initialState: true);
        using var fixture = new SoundFixture();
        using var host = NewHost(log);
        using var device = new TestSoundDevice();
        Assert.That(host.OpenSound(fixture.Mixer, device), Is.True);
        var events = host.OpenEvents<long>(Ticked);
        var played = 0;
        host.OpenView(Drain, frame =>
        {
            while (events.TryRead(out _, out _))
            {
                fixture.Sounds.Play(Ping);
                played++;
            }
        });

        var probe = new Probe(entered, release) { HoldFrom = int.MaxValue };
        var ticker = new Ticker();
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, ticker,
            tick => events.Take(tick, ticker.Made!.OutboundLastTick)));
        Assert.That(SpinWait.SpinUntil(() => host.Tick >= 1, 60_000), Is.True, "the simulation never ticked");
        host.NextFrame(default);

        Assert.That(played, Is.GreaterThanOrEqualTo(2), "the frame read no events back");
        using var view = JsonDocument.Parse(SoundJsonOf(fixture.Mixer, device));
        var playing = view.RootElement.GetProperty("playing").EnumerateArray().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(playing, Has.Count.EqualTo(played), "a voice per event the frame read");
            Assert.That(
                playing.Select(voice => voice.GetProperty("sound").GetString()),
                Is.All.EqualTo(Ping.ToString()));
            Assert.That(
                playing.Select(voice => voice.GetProperty("bus").GetString()),
                Is.All.EqualTo(EffectsBus),
                "the bus the sound's def names");
        });
    }

    [Test]
    public void Report_OfAFrameWithSoundOpen_CountsTheVoicesPlayingTheRefusalsAndTheBlocksMixed()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var fixture = new SoundFixture();
        using var host = NewHost(log);
        using var device = new TestSoundDevice();
        host.OpenSound(fixture.Mixer, device);
        fixture.Sounds.Play(Ping);
        fixture.Sounds.Play(new NamespacedId("base:nothing"));
        var taken = new float[SoundDevice.BlockFrames * Mixer.Channels];

        // The device takes a block, which is what leaves the frame room to mix the next one: without it the
        // handover stays full from the moment the mixer was opened and no frame mixes anything.
        device.TheCallback(taken);
        host.NextFrame(default);

        using var report = JsonDocument.Parse(host.Report.ToJson());
        var sound = report.RootElement.GetProperty("sound");
        Assert.Multiple(() =>
        {
            Assert.That(sound.GetProperty("voicesPlaying").GetInt32(), Is.EqualTo(1), "the one sound that exists");
            Assert.That(sound.GetProperty("voicesRefused").GetInt64(), Is.EqualTo(1), "the one no pack holds");
            Assert.That(sound.GetProperty("blocksMixed").GetInt64(), Is.EqualTo(SoundDevice.BlocksAhead + 1));
            Assert.That(sound.GetProperty("framesPlayed").GetInt64(), Is.EqualTo(SoundDevice.BlockFrames));
            Assert.That(sound.GetProperty("framesAhead").GetInt32(),
                Is.EqualTo(SoundDevice.BlockFrames * SoundDevice.BlocksAhead));
            Assert.That(sound.GetProperty("underruns").GetInt64(), Is.Zero);
        });
    }

    [Test]
    public void Report_OfAFrameOfAHostNoMixerWasOpenedOn_SaysThereIsNoSoundAtAll()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = NewHost(log);

        host.NextFrame(default);

        using var report = JsonDocument.Parse(host.Report.ToJson());
        Assert.That(report.RootElement.GetProperty("sound").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(host.Report.Sound, Is.Null);
    }

    [Test]
    public void OpenSound_OnAHostAlreadyPlayingAMixer_IsRefusedRatherThanLeavingTwoMixersOnOneDevice()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var fixture = new SoundFixture();
        using var host = NewHost(log);
        using var device = new TestSoundDevice();
        host.OpenSound(fixture.Mixer, device);

        using var second = new TestSoundDevice();
        Assert.Throws<InvalidOperationException>(() => host.OpenSound(new Mixer(SoundVoiceLimit), second));
    }

    /// <summary>
    /// The same world, the same seed and the same ticks, once with the frame playing a sound for every event
    /// a tick published and once with no sound at all: the store hashes of the ticks both runs reached are
    /// the same numbers, because nothing of the sound reaches a tick (goal.md, *The simulation never knows*).
    /// </summary>
    [Test]
    public void StateHashes_OfARunWithSoundAndTheSameRunWithout_AreTheSameNumbers()
    {
        var withSound = TheRun(withSound: true);
        var withoutSound = TheRun(withSound: false);

        Assert.Multiple(() =>
        {
            Assert.That(withSound.Hashes, Is.EqualTo(withoutSound.Hashes));
            Assert.That(withSound.Played, Is.GreaterThanOrEqualTo(2), "the run with sound played nothing");
            Assert.That(withoutSound.Played, Is.Zero);

            // Without this the hashes could match because nothing in the world ever changed, and a tick
            // that did read something back from the sound would still pass.
            Assert.That(withSound.MovedWith, Is.GreaterThan(1), "the world's state never moved over the run");
        });
    }

    [Test]
    public void NextFrame_WithSixtyFourSoundsAndAMusicTrackPlaying_AllocatesNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var fixture = new SoundFixture(voiceLimit: GoalSounds + GoalMusicTracks);
        using var host = NewHost(log);
        using var device = new TestSoundDevice();
        host.OpenSound(fixture.Mixer, device);
        fixture.Music.Play(Theme);
        for (var voice = 0; voice < GoalSounds; voice++)
        {
            fixture.Sounds.Play(Drone);
        }

        // The device takes a block between frames, so every frame really mixes one: a frame that mixed
        // nothing would count no bytes for the work the budget is about.
        var taken = new float[SoundDevice.BlockFrames * Mixer.Channels];
        var allocated = Allocation.Measure(WarmedFrames, MeasuredFrames, _ =>
        {
            device.TheCallback(taken);
            host.NextFrame(default);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                fixture.Mixer.Playing,
                Is.EqualTo(GoalSounds + GoalMusicTracks),
                "every voice was still playing through the measured frames");
            Assert.That(host.Report.Sound!.Value.BlocksMixed, Is.GreaterThan(WarmedFrames),
                "the frames mixed blocks rather than standing still");
            Assert.That(device.Underruns, Is.Zero, "the frame thread fell behind the device");
        });
    }

    private static (string[] Hashes, int Played, int MovedWith) TheRun(bool withSound)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var fixture = new SoundFixture();
        using var host = NewHost(log);
        using var device = new TestSoundDevice();
        if (withSound)
        {
            host.OpenSound(fixture.Mixer, device);
        }

        var events = host.OpenEvents<long>(Ticked);
        var played = 0;
        host.OpenView(Drain, frame =>
        {
            while (events.TryRead(out _, out _))
            {
                if (!withSound)
                {
                    continue;
                }

                fixture.Sounds.Play(Ping);
                played++;
            }
        });

        World? world = null;

        // Held inside the tick after the last one compared, so both runs are read at exactly the same tick
        // whatever pace each ran at: a free-running world would tick its early hashes out of the trail.
        var probe = new Probe(entered, release) { HoldFrom = HashedTicks, Connect = built => world = built };
        var ticker = new Ticker();
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, ticker,
            tick => events.Take(tick, ticker.Made!.OutboundLastTick)));
        Assert.That(entered.Wait(60_000), Is.True, "the run never reached its ticks");
        for (var frame = 0; frame < 4; frame++)
        {
            host.NextFrame(default);
        }

        var trail = HashesUpTo(world!.HashTrail);
        release.Set();
        host.RequestStop();
        Assert.That(SpinWait.SpinUntil(() => probe.Driver is { IsAlive: false }, 60_000), Is.True, "the run never stopped");
        host.Dispose();
        return (trail.Hashes, played, trail.MovedWith);
    }

    // The store hashes of every tick up to the one both runs are compared at, as one line each, and how many
    // numbers the ticker's own store took over them: two runs differ in whichever line they first differ in.
    private static (string[] Hashes, int MovedWith) HashesUpTo(Sim.HashTrail trail)
    {
        var lines = new List<string>(trail.Count);
        var movedWith = new HashSet<ulong>();
        var reachedTheLast = false;
        for (var at = 0; at < trail.Count; at++)
        {
            var entry = trail[at];
            if (entry.Tick >= HashedTicks)
            {
                continue;
            }

            lines.Add(FormattableString.Invariant($"{entry.Tick} {entry.Store} {entry.Hash}"));
            reachedTheLast |= entry.Tick == HashedTicks - 1;
            if (entry.Store == Ticker.Counted)
            {
                movedWith.Add(entry.Hash);
            }
        }

        Assert.That(reachedTheLast, Is.True, "the trail no longer holds the ticks the runs are compared at");
        return ([.. lines], movedWith.Count);
    }

    private static GameHost NewHost(JsonLinesLog log) =>
        new(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);

    private static string SoundJsonOf(Mixer mixer, SoundDevice device)
    {
        using var output = new MemoryStream();
        AudioStateJson.Write(mixer, device, output, from: 0, limit: 64);
        return System.Text.Encoding.UTF8.GetString(output.ToArray());
    }

    /// <summary>
    /// A scratch pack holding one sound and one music track, loaded beside the engine's own audio pack so
    /// the buses are the ones the engine ships, with the mixer a frame plays it all through. Every file goes
    /// through the layered lookup a mod's would (.claude/rules/moddability.md).
    /// </summary>
    private sealed class SoundFixture : IDisposable
    {
        private readonly AudioPacks _written = new();
        private readonly PackSet _packs;

        internal SoundFixture(int voiceLimit = SoundVoiceLimit)
        {
            _written.Write(
                "base",
                AudioDefs.File(
                    AudioDefs.Sound("base:ping", "ping.wav"),
                    AudioDefs.Sound("base:drone", "drone.wav", loops: "true"),
                    AudioDefs.Music("base:theme", "theme.ogg", loops: "true")),
                (PingFile, Fixture.Bytes("chime.wav")),
                (DroneFile, Fixture.Bytes("chime.wav")),
                (ThemeFile, Fixture.Bytes("chime.ogg")));
            _packs = _written.OpenBesideTheEnginesOwn("base");
            Assert.That(_packs.Errors, Is.Empty);
            Mixer = new Mixer(voiceLimit);
            Sounds = new PackSounds(_packs.Lookup, Mixer);
            Music = new PackMusic(_packs.Lookup, Mixer);
            var load = ContentLoad.Of(
                _packs,
                ModuleDefTypes.Of(new SoundModule()),
                new RuleValueCatalogue([]),
                (defs, faults) =>
                {
                    Sounds.Load(defs, faults);
                    Music.Load(defs, faults);
                });
            Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors.Select(fault => fault.Message)));
        }

        internal Mixer Mixer { get; }

        internal PackSounds Sounds { get; }

        internal PackMusic Music { get; }

        public void Dispose()
        {
            Music.Dispose();
            _packs.Dispose();
            _written.Dispose();
        }
    }
}
