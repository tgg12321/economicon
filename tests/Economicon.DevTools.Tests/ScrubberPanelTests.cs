// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What the scrubber panel shows and refuses, driven by widget ID over a stand-in for the playback a game's
/// own program hands in: the recording open, where it stands, how far a jump has got, why it stopped, and
/// what a name or a tick the panel cannot use is answered with
/// (work/m5-replay-scrubber/plan.json, T4).
/// </summary>
[NonParallelizable]
public class ScrubberPanelTests
{
    /// <summary>What the panel says where the program composing the tools scrubs no recording at all.</summary>
    private const string NothingToScrub = "This program is not scrubbing a recording.";

    [Test]
    public void TheScrubber_OverAProgramThatScrubsNothing_SaysSoRatherThanStandingBlank()
    {
        using var tools = ScrubberDriven.Open();

        tools.Frame();

        Assert.That(tools.Shown(ScrubberDriven.State), Is.EqualTo(NothingToScrub));
    }

    [Test]
    public void OpenTheRecording_OverAProgramThatScrubsNothing_IsRefusedWithThatReason()
    {
        using var tools = ScrubberDriven.Open();
        tools.Type(ScrubberDriven.Name, "core-load");

        tools.Click(ScrubberDriven.OpenIt);

        Assert.That(tools.Shown(ScrubberDriven.Answer), Is.EqualTo(NothingToScrub));
    }
}
