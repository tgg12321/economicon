// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// What a host gets from a sound device: the mixer's samples handed to a thread of the device's own with
/// neither thread waiting on the other, a device that is not there said once and the game going on without
/// it, and a device that goes or changes picked up again on the machine's new default. No test here opens a
/// real device; the machine's own is <c>SystemSoundDeviceTests</c> (work/engine-audio/progress.md, T7).
/// </summary>
internal sealed class SoundDeviceTests
{
    private const int VoiceLimit = 4;

    private const float FullVolume = 1f;
    private const float OwnPitch = 1f;
    private const bool Once = false;
    private const bool Looping = true;

    private const float AFrameAt60Fps = 1f / 60f;

    // Longer than any of these calls takes on the busiest machine, and only reached by a call that waited on
    // the other thread: a passing test never comes near it.
    private const int NeverWaitsThisLongMilliseconds = 2_000;

    private static Bus OnNoBus => default;

    private const int TheWholeHandover = SoundDevice.BlockFrames * SoundDevice.BlocksAhead * Mixer.Channels;

    private static int AFrameOf60FpsInSamples =>
        (int)MathF.Round(AFrameAt60Fps * Mixer.SampleRate) * Mixer.Channels;

    // One stereo frame, so a voice playing it is over after a single frame of the mix.
    private static readonly float[] OneFrame = [0.5f, -0.5f];

    // A second of the same value in every channel, so a voice playing it is still playing after any mix
    // these tests run and every sample of the mix is a number the test can name.
    private static readonly float[] ASecond =
        [.. Enumerable.Repeat(0.5f, Mixer.SampleRate * Mixer.Channels)];

    private MemoryStream _output = null!;
    private JsonLinesLog _log = null!;
    private JsonLinesLogger _logger = null!;
    private LogLines _lines = null!;

    [SetUp]
    public void CreateTheLog()
    {
        _output = new MemoryStream();
        _log = new JsonLinesLog(_output, world: 1, LogLevel.Information);
        _logger = _log.CreateLogger("economicon.audio");
        _lines = new LogLines(_log, _output);
    }

    [TearDown]
    public void DisposeTheLog()
    {
        _log.Dispose();
        _output.Dispose();
    }

    [Test]
    public void Play_WithNoDeviceToOpen_SaysSoOnceHoweverManySoundsArePlayed()
    {
        var mixer = new Mixer(VoiceLimit);
        using var device = new TestSoundDevice(_logger, aDeviceToOpen: false);

        Assert.That(device.Play(mixer), Is.False);
        for (var sound = 0; sound < 20; sound++)
        {
            mixer.Play(ASound(OneFrame), OnNoBus, FullVolume, OwnPitch, Once);
            device.Pump(AFrameAt60Fps);
        }

        Assert.That(
            _lines.NewMessages().Where(line => line.Contains("sound device", StringComparison.Ordinal)).ToArray(),
            Has.Length.EqualTo(1));
    }

    [Test]
    public void Pump_WithNoDeviceToOpen_PlaysSoundsOutAndRefusesThemExactlyAsADeviceWould()
    {
        var mixer = new Mixer(VoiceLimit);
        using var device = new TestSoundDevice(_logger);
        device.Play(mixer);
        var without = new Mixer(VoiceLimit);
        using var none = new TestSoundDevice(_logger, aDeviceToOpen: false);
        none.Play(without);
        var frame = new float[AFrameOf60FpsInSamples];

        // More sounds than the voice limit holds, played in the same order over the same frames on both: the
        // device's thread takes the samples of one, and with no device the frame's own pump drops the other's.
        for (var round = 0; round < 60; round++)
        {
            for (var sound = 0; sound < VoiceLimit + 2; sound++)
            {
                mixer.Play(ASound(OneFrame), OnNoBus, FullVolume, OwnPitch, Once);
                without.Play(ASound(OneFrame), OnNoBus, FullVolume, OwnPitch, Once);
            }

            device.TheCallback(frame);
            device.Pump(AFrameAt60Fps);
            none.Pump(AFrameAt60Fps);
        }

        Assert.Multiple(() =>
        {
            Assert.That(without.Refusals, Is.EqualTo(mixer.Refusals));
            Assert.That(without.Playing, Is.EqualTo(mixer.Playing));
            Assert.That(none.Ahead, Is.EqualTo(device.Ahead));
            Assert.That(none.Underruns, Is.Zero);
        });
    }

    [Test]
    public void Pump_WhenTheDeviceHasGone_SaysSoOnceAndPlaysOnTheNewDefaultWithALoopingVoiceStillLooping()
    {
        var mixer = new Mixer(VoiceLimit);
        using var device = new TestSoundDevice(_logger);
        device.Play(mixer);
        var voice = mixer.Play(ASound(ASecond), OnNoBus, FullVolume, OwnPitch, Looping);

        // Everything mixed before the voice started is taken and the handover filled again, so what is left
        // in it is the voice itself: that is what has to still be there after the device changes.
        device.TheCallback(new float[TheWholeHandover]);
        device.Pump(AFrameAt60Fps);
        _ = _lines.NewMessages();

        device.Report(SoundDeviceChange.Gone);
        device.Pump(AFrameAt60Fps);

        var said = _lines.NewMessages();
        var heard = new float[AFrameOf60FpsInSamples];
        device.TheCallback(heard);
        Assert.Multiple(() =>
        {
            Assert.That(device.Playing, Is.True, "sound did not return on the machine's new default device");
            Assert.That(device.Opens, Is.EqualTo(2), "the new default was not opened exactly once");
            Assert.That(device.Closes, Is.EqualTo(1), "the device that went was not closed");
            Assert.That(said, Has.Length.EqualTo(1), "a device that changed was not said exactly once");
            Assert.That(mixer.IsPlaying(voice), Is.True, "the looping voice stopped when the device changed");
            Assert.That(heard[0], Is.EqualTo(0.5f), "the looping voice was not heard on the new device");
            Assert.That(device.Underruns, Is.Zero, "the change left a gap in the sound");
        });
    }

    [Test]
    public void Pump_WhenTheSystemMovedTheSamplesItself_SaysSoOnceAndOpensNothing()
    {
        var mixer = new Mixer(VoiceLimit);
        using var device = new TestSoundDevice(_logger);
        device.Play(mixer);
        _ = _lines.NewMessages();

        device.Report(SoundDeviceChange.Moved);
        device.Pump(AFrameAt60Fps);
        device.Pump(AFrameAt60Fps);

        Assert.Multiple(() =>
        {
            Assert.That(_lines.NewMessages(), Has.Length.EqualTo(1));
            Assert.That(device.Opens, Is.EqualTo(1));
            Assert.That(device.Closes, Is.Zero);
            Assert.That(device.Playing, Is.True);
        });
    }

    [Test]
    public void Pump_WhenADeviceAppearsWhereThereWasNone_PlaysOnItAndSaysSoOnce()
    {
        var mixer = new Mixer(VoiceLimit);
        using var device = new TestSoundDevice(_logger, aDeviceToOpen: false);
        Assert.That(device.Play(mixer), Is.False);
        _ = _lines.NewMessages();

        device.ADeviceToOpen = true;
        device.Report(SoundDeviceChange.Appeared);
        device.Pump(AFrameAt60Fps);

        Assert.Multiple(() =>
        {
            Assert.That(device.Playing, Is.True);
            Assert.That(device.Opens, Is.EqualTo(1));
            Assert.That(_lines.NewMessages(), Has.Length.EqualTo(1));
        });
    }

    [Test]
    public void Pump_WhileTheDevicesCallbackIsInside_ReturnsWithoutWaitingOnIt()
    {
        var mixer = new Mixer(VoiceLimit);
        using var device = new TestSoundDevice();
        device.Play(mixer);
        device.LetTheCallbackGo.Reset();
        var inTheCallback = Task.Run(() => device.TheCallback(new float[AFrameOf60FpsInSamples]));
        Assert.That(device.TheCallbackIsIn.Wait(NeverWaitsThisLongMilliseconds), Is.True);

        // Every call a game makes while the device's thread is inside the callback, the frame's own mixing
        // among them, with a stopwatch on all of them: one that took a lock the callback holds would not
        // return until the callback let go.
        var watch = Stopwatch.StartNew();
        var voice = mixer.Play(ASound(ASecond), OnNoBus, FullVolume, OwnPitch, Looping);
        mixer.SetVolume(voice, 0.5f);
        mixer.FadeOut(voice, seconds: 1f);
        mixer.Stop(voice);
        var second = mixer.Play(ASound(ASecond), OnNoBus, FullVolume, OwnPitch, Looping);
        device.Pump(AFrameAt60Fps);
        watch.Stop();

        device.LetTheCallbackGo.Set();
        Assert.That(inTheCallback.Wait(NeverWaitsThisLongMilliseconds), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(NeverWaitsThisLongMilliseconds));
            Assert.That(mixer.IsPlaying(second), Is.True);
            Assert.That(mixer.IsPlaying(voice), Is.False);
        });
    }

    [Test]
    public void Take_OfMoreSamplesThanTheFrameHasMixed_PlaysSilenceAndCountsTheUnderrunOnce()
    {
        var mixer = new Mixer(VoiceLimit);
        using var device = new TestSoundDevice();
        device.Play(mixer);
        mixer.Play(ASound(ASecond), OnNoBus, FullVolume, OwnPitch, Looping);
        var everythingMixed = new float[TheWholeHandover];
        device.TheCallback(everythingMixed);

        // Asked for again with nothing left in the handover and no frame in between to mix any.
        var dry = new float[Mixer.Channels * 4];
        device.TheCallback(dry);
        device.TheCallback(dry);

        Assert.Multiple(() =>
        {
            Assert.That(dry, Is.All.Zero, "a device that ran dry heard something other than silence");
            Assert.That(device.Underruns, Is.EqualTo(1), "one stretch of running dry was counted more than once");
            Assert.That(device.UnderrunFrames, Is.EqualTo(8));
        });
    }

    private static Sound ASound(float[] samples) => new(samples, Mixer.SampleRate);
}
