// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Audio;
using Economicon.Audio.Tests;
using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The stand-in presentation mod playing sound out of content packs (goal.md of engine-audio, *Mods*): the
/// base pack ships the shop's bell, the mod pack ships a chime of its own, and the samples the mixer rendered
/// are read back here, so a sound the layered lookup resolves to the wrong pack's file fails. The mod reaches
/// the audio assembly through its public API alone, which <c>PresentationArchitectureTests</c> holds it to.
/// </summary>
internal sealed class WidgetBellTests
{
    // Two stereo frames each, as the 16-bit values a WAVE file holds and the samples they decode to: the
    // base pack's bell and the chime only the mod ships are told apart by their samples alone.
    private static readonly short[] BellFrames = [16_384, -16_384];
    private static readonly float[] BellSamples = [0.5f, -0.5f];

    private static readonly short[] ChimeFrames = [-8_192, 8_192];
    private static readonly float[] ChimeSamples = [-0.25f, 0.25f];

    private AudioPacks _packs = null!;

    [SetUp]
    public void WriteThePacks()
    {
        _packs = new AudioPacks();
        _packs.Write(
            "base",
            AudioDefs.File(AudioDefs.Sound(WidgetBell.Bell.ToString(), "bell.wav")),
            (PackSounds.PathOf(WidgetBell.Bell, "bell.wav"), WaveFile.Stereo(BellFrames)));
        _packs.Write(
            "testmod",
            AudioDefs.File(AudioDefs.Sound(WidgetBell.Chime.ToString(), "chime.wav")),
            (PackSounds.PathOf(WidgetBell.Chime, "chime.wav"), WaveFile.Stereo(ChimeFrames)));
    }

    [TearDown]
    public void RemoveThePacks() => _packs.Dispose();

    [Test]
    public void Ring_ForTheBellTheBaseGameShips_PlaysThatPacksFile()
    {
        using var packs = _packs.OpenBesideTheEnginesOwn("base", "testmod");
        var bell = new WidgetBell(packs.Lookup);
        var load = Load(packs, bell);

        var rung = bell.Ring();

        var mixed = new float[BellSamples.Length];
        bell.MixTheNextBlock(mixed);
        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(rung.Exists, Is.True);
            Assert.That(mixed, Is.EqualTo(BellSamples).AsCollection);
        });
    }

    [Test]
    public void ChimeIn_ForTheSoundOnlyThisModShips_PlaysTheModsOwnFile()
    {
        using var packs = _packs.OpenBesideTheEnginesOwn("base", "testmod");
        var bell = new WidgetBell(packs.Lookup);
        var load = Load(packs, bell);

        var chimed = bell.ChimeIn();

        var mixed = new float[ChimeSamples.Length];
        bell.MixTheNextBlock(mixed);
        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(chimed.Exists, Is.True);
            Assert.That(mixed, Is.EqualTo(ChimeSamples).AsCollection);
        });
    }

    [Test]
    public void Ringing_WithBothTheBellAndTheChimePlaying_IsTwoVoicesOnTheBusTheirDefsLeftOut()
    {
        using var packs = _packs.OpenBesideTheEnginesOwn("base", "testmod");
        var bell = new WidgetBell(packs.Lookup);
        Load(packs, bell);

        bell.Ring();
        bell.ChimeIn();

        Assert.That(bell.Ringing, Is.EqualTo(2));
    }

    private static ContentLoad Load(PackSet packs, WidgetBell bell)
    {
        IModule[] modules = [new SoundModule()];
        return ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), bell.LoadWhatItRings);
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(error => error.Message));
}
