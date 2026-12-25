// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Audio;
using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Presentation;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    /// <summary>
    /// The sample's scene plays its chime for a press of the key its packs bind, out of the pack that holds
    /// the sound, and plays nothing on a frame nobody pressed anything in. No device is opened here: the
    /// voice is read out of the mixer and the samples are rendered to memory, which is how sound is checked
    /// with nobody listening (goal.md of engine-audio, *Agents can hear by reading*).
    /// </summary>
    [Test]
    public void SampleSceneSound_OnTheFrameTheScenesBoundKeyWasPressedIn_PlaysTheChimeItsPacksHold()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        using var sounds = new SceneSounds(packs.Lookup);
        LoadTheScenesSounds(packs, sounds);
        using var host = new GameHost(
            log,
            new RendererSettings(2, FiguresTheTickTestsPublish + SceneView.MostMarkers, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        var view = new SceneView(
            FiguresTheTickTestsPublish,
            PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
            TheSampleLook(packs, log, host.Bindings),
            sounds);
        view.Open(host, () => { }, () => { });
        Publish(view.Handover, tick: 0, east: 0, north: 0, tint: 1);
        DrawUntilUploaded(host, sprites: FiguresTheTickTestsPublish, ground: FiguresTheTickTestsPublish);
        var beforeThePress = sounds.Mixer.Playing;

        Press(host, click: false);
        host.NextFrame(SampleSceneBackground);

        var block = new float[SoundFrames * Mixer.Channels];
        sounds.Mixer.Render(block);
        Assert.Multiple(() =>
        {
            Assert.That(beforeThePress, Is.Zero, "a frame nobody pressed anything in played a sound");
            Assert.That(sounds.Mixer.Playing, Is.EqualTo(1));
            Assert.That(sounds.Mixer.PlayingAt(0).Sound, Is.EqualTo(SceneSounds.Chime));
            Assert.That(block, Has.Some.Not.Zero, "the chime was playing but mixed silence");
            Assert.That(
                host.Report.Sound,
                Is.Null,
                "a host nobody asked for sound from opened a mixer of its own");
        });
    }

    /// <summary>
    /// A host that was not built to play sound has no device to open, and says so rather than failing late
    /// or quietly playing nothing: the sample's switch is what starts the platform's sound side.
    /// </summary>
    [Test]
    public void OpenSound_OnAHostNotBuiltToPlaySound_SaysSoRatherThanOpeningADevice()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(
            log, new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame), 16, 16);

        Assert.That(
            () => host.OpenSound(new Mixer(4)),
            Throws.InvalidOperationException.With.Message.Contains("not built to play sound"));
    }

    // Enough frames of the mix to be past the chime's silent first sample.
    private static int SoundFrames => 64;

    // The scene's sound defs, read off the same packs the look came from. Its own load because the sounds are
    // the one part of the scene's content a run without them never reads.
    private static void LoadTheScenesSounds(PackSet packs, SceneSounds sounds)
    {
        IModule[] modules = [new EngineDefsModule(), new SampleModule(), new SampleLookModule()];
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), sounds.Load);
        Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors.Select(error => error.Message)));
    }
}
