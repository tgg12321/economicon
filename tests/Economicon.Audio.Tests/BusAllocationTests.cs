// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// What setting a bus's volume or mute costs the heap. A volume slider moves every frame it is dragged and a
/// game may mute music the moment a window loses focus, so neither may collect
/// (goal.md, *Performance*: 0 bytes per frame).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class BusAllocationTests
{
    private const int VoiceLimit = 4;

    private const int WarmUpRounds = 20;
    private const int MeasuredRounds = 500;

    [Test]
    public void SettingABusesVolumeAndMute_OnTheEnginesOwnBuses_AllocatesNothing()
    {
        using var packs = PackSet.Open([AudioPacks.TheEnginesOwn]);
        var mixer = new Mixer(VoiceLimit);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new SoundModule()),
            new RuleValueCatalogue([]),
            mixer.Buses.Load,
            new PackSounds(packs.Lookup, mixer).Load);
        Assert.That(load.Ok, Is.True);
        var music = mixer.Buses.Find(new NamespacedId("economicon.audio:music"));

        var allocated = Allocation.Measure(WarmUpRounds, MeasuredRounds, round =>
        {
            mixer.Buses.SetVolume(music, 1f / (round + 1));
            mixer.Buses.SetMuted(music, muted: true);
            mixer.Buses.SetMuted(music, muted: false);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(mixer.Buses.IsMuted(music), Is.False);
        });
    }
}
