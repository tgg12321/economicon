// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Audio;
using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// The machine's own playback device through SDL3: it opens, it takes the mixer's samples on SDL's thread,
/// and it closes. Every test here is held to SDL's dummy backend, which takes samples at a device's pace and
/// plays none, so no check on the owner's PC or on a build machine ever opens a real device
/// (goal.md, *Risks and unknowns*; work/engine-audio/progress.md, T7).
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class SystemSoundDeviceTests
{
    /// <summary>
    /// SDL's backend that takes samples at a real device's pace and plays none. Named with an overriding hint
    /// inside the App, so it wins over whatever SDL's own SDL_AUDIO_DRIVER variable says on the machine.
    /// </summary>
    private const string Silent = "dummy";

    private const int VoiceLimit = 4;
    private const float FullVolume = 1f;
    private const float OwnPitch = 1f;

    private const float AFrameAt144Fps = 1f / 144f;

    // A tenth of a second of sound played through SDL's own device, which takes it at a real device's pace:
    // several of its asks, and well inside the fast tier's second.
    private const int FramesToHear = Mixer.SampleRate / 10;

    // SDL's device takes samples in real time, so a machine that stops this program for a few hundredths of a
    // second leaves a gap in the sound. A frame thread that falls behind by itself does so every time, so one run
    // with no gap tells the two apart.
    private const int MostRuns = 5;

    // Far longer than SDL's device takes to ask for a tenth of a second, and only reached by a device that
    // never asked at all: a passing test never waits on it.
    private const long GiveUpAfterMilliseconds = 10_000;

    private static Bus OnNoBus => default;

    [Test]
    public void Backend_OfAnAppCreatedForTheseTests_IsSdlsSilentOne()
    {
        // The hold itself: with this gone, every test in this fixture would open the machine's real device and
        // the owner would hear his own PC make noise while agents work.
        using var app = AppThatPlaysSound();

        Assert.That(SystemSoundDevice.Backend, Is.EqualTo(Silent));
    }

    [Test]
    public void SystemSoundDevice_OnAnAppThatStartedNoAudio_SaysSoRatherThanPlayingNothing()
    {
        using var app = new App(createGpuDevice: false, videoDriver: Silent);

        var refused = Assert.Throws<PlatformException>(() => new SystemSoundDevice(app));

        Assert.That(refused.Message, Does.Contain("playSound"));
    }

    [Test]
    public void Play_OnTheDefaultDevice_TakesTheMixersSamplesOnSdlsOwnThread()
    {
        using var app = AppThatPlaysSound();
        var underruns = UnderrunsOfPlayingOnTheDefaultDevice(app);
        for (var run = 1; run < MostRuns && underruns > 0; run++)
        {
            underruns = UnderrunsOfPlayingOnTheDefaultDevice(app);
        }

        Assert.That(underruns, Is.Zero, $"the frame thread fell behind SDL's device in each of {MostRuns} runs");
    }

    private static long UnderrunsOfPlayingOnTheDefaultDevice(App app)
    {
        var mixer = new Mixer(VoiceLimit);
        using var device = new SystemSoundDevice(app);
        mixer.Play(ALoopingSecond(), OnNoBus, FullVolume, OwnPitch, loops: true);

        Assert.That(device.Play(mixer), Is.True, "SDL opened no device under its own silent backend");
        PumpUntilPlayed(device, FramesToHear);

        Assert.Multiple(() =>
        {
            Assert.That(device.Played, Is.AtLeast(FramesToHear), "SDL's thread never asked for the samples");
            Assert.That(mixer.IsPlaying(mixer.PlayingAt(0).Voice), Is.True);
        });
        return device.Underruns;
    }

    [Test]
    public void Dispose_OfADevicePlaying_StopsSdlAskingForSamples()
    {
        using var app = AppThatPlaysSound();
        var mixer = new Mixer(VoiceLimit);
        var device = new SystemSoundDevice(app);
        mixer.Play(ALoopingSecond(), OnNoBus, FullVolume, OwnPitch, loops: true);
        device.Play(mixer);
        PumpUntilPlayed(device, FramesToHear);

        device.Dispose();
        var played = device.Played;

        // Nothing happening has no condition to wait on, so this waits out a stretch longer than SDL's device
        // takes to ask again: a stream still bound to a device would have taken more over it.
        Yield(FramesToHear * 2 * 1_000L / Mixer.SampleRate);

        Assert.Multiple(() =>
        {
            Assert.That(device.Playing, Is.False);
            Assert.That(device.Played, Is.EqualTo(played), "SDL took samples after the device was disposed of");
        });
    }

    // An App with SDL's audio subsystem started and held to the silent backend, and with no GPU device and no
    // window: nothing here draws.
    private static App AppThatPlaysSound() =>
        new(createGpuDevice: false, videoDriver: "dummy", playSound: true, audioDriver: Silent);

    // A second of the same sample in every channel, looping, so the device never runs out of sound to take.
    private static Sound ALoopingSecond() =>
        new(Enumerable.Repeat(0.5f, Mixer.SampleRate * Mixer.Channels).ToArray(), Mixer.SampleRate);

    // Pumps the device as a host would until SDL's own device has taken the frames asked for, which is the
    // condition that says the device is really playing.
    private static void PumpUntilPlayed(SystemSoundDevice device, long frames)
    {
        var giveUpAt = Environment.TickCount64 + GiveUpAfterMilliseconds;
        while (device.Played < frames)
        {
            Assert.That(
                Environment.TickCount64, Is.LessThan(giveUpAt), "SDL's device asked for no samples at all");
            device.Pump(AFrameAt144Fps);
            Thread.Yield();
        }
    }

    private static void Yield(long milliseconds)
    {
        var until = Environment.TickCount64 + milliseconds;
        while (Environment.TickCount64 < until)
        {
            Thread.Yield();
        }
    }
}
