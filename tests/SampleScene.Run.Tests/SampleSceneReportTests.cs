// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace SampleScene.Run.Tests;

/// <summary>
/// The only thing a run of the sample writes about itself. An agent reads it instead of a window, so what it
/// carries is checked here: the picture it wrote, what drew it, and the host's own frame report whole.
/// </summary>
[TestFixture]
public sealed class SampleSceneReportTests
{
    [Test]
    public void ToJson_OfACapture_CarriesThePictureThatWasWrittenAndWhatDrewIt()
    {
        var json = JsonDocument.Parse(Report("pictures/scene.png", "vulkan").ToJson()).RootElement;

        Assert.That(json.GetProperty("capture").GetString(), Is.EqualTo("pictures/scene.png"));
        Assert.That(json.GetProperty("gpuBackend").GetString(), Is.EqualTo("vulkan"));
    }

    [Test]
    public void ToJson_OfAWindowedRun_HasNoPictureAndNoBackendRatherThanInventingThem()
    {
        var json = JsonDocument.Parse(Report(capture: null, backend: null).ToJson()).RootElement;

        Assert.That(json.GetProperty("capture").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(json.GetProperty("gpuBackend").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public void ToJson_OfARunWithTheToolsOpen_SaysThisBuildHasThemAndWhatTheyDrew()
    {
        var json = JsonDocument.Parse(Report("scene.png", "vulkan").ToJson()).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(json.GetProperty("developmentTools").GetBoolean(), Is.True);
            Assert.That(json.GetProperty("toolsQuadsDrawn").GetInt32(), Is.EqualTo(13));
            Assert.That(json.GetProperty("toolsGlyphsDrawn").GetInt32(), Is.EqualTo(111));
        });
    }

    [Test]
    public void ToJson_OfARunOfABuildWithoutTheTools_SaysSoRatherThanLeavingItOut()
    {
        var without = Report("scene.png", "vulkan") with { DevelopmentTools = false, ToolsDrawn = default };

        var json = JsonDocument.Parse(without.ToJson()).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(json.GetProperty("developmentTools").GetBoolean(), Is.False);
            Assert.That(json.GetProperty("toolsQuadsDrawn").GetInt32(), Is.Zero);
            Assert.That(json.GetProperty("toolsGlyphsDrawn").GetInt32(), Is.Zero);
        });
    }

    [Test]
    public void ToJson_OfARunThatDrewSteadyFrames_SaysHowManyAndWhatTheyAllocated()
    {
        var json = JsonDocument.Parse(Report("scene.png", "vulkan").ToJson()).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(json.GetProperty("steadyFrames").GetInt32(), Is.EqualTo(4));
            Assert.That(json.GetProperty("steadyFrameBytes").GetInt64(), Is.Zero);
        });
    }

    [Test]
    public void ToJson_OfARunThatDrewNoSteadyFrame_WritesNullRatherThanLeavingTheKeyOut()
    {
        var none = Report("scene.png", "vulkan") with { SteadyFrames = 0, SteadyFrameBytes = null };

        var json = JsonDocument.Parse(none.ToJson()).RootElement;

        Assert.That(json.GetProperty("steadyFrameBytes").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public void ToJson_OfARunInModDevelopmentMode_NestsWhatTheSavesCameToWhole()
    {
        var json = JsonDocument.Parse(Report("scene.png", "vulkan").ToJson()).RootElement;

        var reloads = json.GetProperty("presentationReloads");
        Assert.That(reloads.GetProperty("saves").GetInt32(), Is.EqualTo(2));
        Assert.That(reloads.GetProperty("reads").GetInt32(), Is.EqualTo(1));
    }

    [Test]
    public void ToJson_OfARunThatWatchedNothing_WritesNullRatherThanLeavingThatKeyOut()
    {
        var watching = Report("scene.png", "vulkan");
        var without = watching with { Reloads = watching.Reloads with { Presentation = null } };

        var json = JsonDocument.Parse(without.ToJson()).RootElement;

        Assert.That(json.GetProperty("presentationReloads").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public void ToJson_OfAnyRun_NestsTheHostsOwnFrameReportWhole()
    {
        var json = JsonDocument.Parse(Report("scene.png", "vulkan").ToJson()).RootElement;

        var host = json.GetProperty("host");
        Assert.That(host.GetProperty("hostFrame").GetInt64(), Is.EqualTo(7));
        Assert.That(host.GetProperty("render").GetProperty("passes").GetInt32(), Is.EqualTo(2));
    }

    [Test]
    public void Complete_OfARunThatDrewTheWholeSceneAndItsTick_IsTrue()
    {
        Assert.That(Report("scene.png", "vulkan").Complete, Is.True);
    }

    [Test]
    public void Complete_OfARunShortAFigureWhoseMarkerMakesUpItsSprites_IsFalse()
    {
        // The press marker is a sprite of the frame too. A run that drew seven figures and one marker has
        // the nine sprites a whole pressed scene has, and is still a scene with a figure missing.
        var whole = Report("scene.png", "vulkan");
        var missing = whole with { SpritesDrawn = 9, FiguresDrawn = SampleSceneReport.Figures - 1 };

        Assert.That(missing.Complete, Is.False);
    }

    /// <summary>
    /// What a scrubbing run says about a jump its playback failed. A jump fails on the playback's own
    /// thread and not on the one that asked for it, so a run whose playback stands stuck would otherwise
    /// report nothing stopped and nothing refused over it (work/m5-replay-scrubber/plan.json, T9).
    /// </summary>
    [Test]
    public void ToJson_OfAScrubbingRunWhoseJumpFailed_NamesWhatItFailedWith()
    {
        var scrubbing = new ScrubbedRecording(
            Recording: "runs/scrubbed",
            Tick: 7,
            LastTick: 31,
            GoingTo: 40,
            Jumping: false,
            Stopped: null,
            StoppedAt: -1,
            Refusal: null,
            Failure: "The recording could not be read.");

        var json = JsonDocument.Parse((Report("scene.png", "vulkan") with { Scrubbing = scrubbing }).ToJson())
            .RootElement.GetProperty("scrubbing");

        Assert.That(json.GetProperty("failure").GetString(), Is.EqualTo("The recording could not be read."));
    }

    /// <summary>And a scrubbing run nothing failed names that too, rather than leaving the key out.</summary>
    [Test]
    public void ToJson_OfAScrubbingRunNothingFailed_SaysSoRatherThanLeavingTheKeyOut()
    {
        var scrubbing = new ScrubbedRecording(
            Recording: "runs/scrubbed",
            Tick: 7,
            LastTick: 31,
            GoingTo: 7,
            Jumping: false,
            Stopped: null,
            StoppedAt: -1,
            Refusal: null,
            Failure: null);

        var json = JsonDocument.Parse((Report("scene.png", "vulkan") with { Scrubbing = scrubbing }).ToJson())
            .RootElement.GetProperty("scrubbing");

        Assert.That(json.GetProperty("failure").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    private static SampleSceneReport Report(string? capture, string? backend) =>
        new(
            ContentRoot: "packs",
            Packs: ["sample", "sample.scene"],
            Variant: "base",
            Seed: 3,
            Capture: capture,
            Width: 320,
            Height: 192,
            Frames: 5,
            RequestedTick: 2,
            PublicationTick: 2,
            SpritesDrawn: 9,
            SpritesSkipped: 0,
            FiguresDrawn: 8,
            GlyphsDrawn: 1,
            GlyphsPending: 0,
            DevelopmentTools: true,
            ToolsDrawn: new ToolsDrawn(Quads: 13, Glyphs: 111),
            TunablesListed: "sample:scene-east-span whole 1 to 16 = 8",
            Reloads: new ReloadsSeen(
                Recorded: 1, WhyTheWorldKeptItsContent: null, Presentation: """{"saves":2,"reads":1}"""),
            SteadyFrames: 4,
            SteadyFrameBytes: 0,
            GpuBackend: backend,
            Host: """{"hostFrame":7,"render":{"passes":2}}""");
}
