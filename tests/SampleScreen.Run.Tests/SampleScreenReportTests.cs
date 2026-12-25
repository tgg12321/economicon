// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.UI;
using NUnit.Framework;

namespace SampleScreen.Run.Tests;

/// <summary>
/// What one run of the sample screen says it did, which is the only thing it writes: an agent reads it to
/// see the run worked without a window being opened (design principle 7), so every field it names has to be
/// there and the host's own frame report has to come through whole.
/// </summary>
public class SampleScreenReportTests
{
    private const string HostReport = "{\"hostFrame\":4,\"responseFrame\":null}";

    private const string UiReport =
        "{\"widgetsLaidOut\":5,\"glyphRunsRebuilt\":2,\"rowsLaidOut\":15,\"rowsDrawn\":15,"
        + "\"uiDrawCalls\":1,\"hitTests\":0,\"focusedWidget\":-1}";

    private static readonly string[] ThePacksLoaded = ["economicon.ui", "samplescreen"];

    [Test]
    public void ToJson_OfARunThatDrewTheScreen_NamesTheScreenTheWidgetsTheTickAndWhatTheFramesCost()
    {
        var json = JsonDocument.Parse(Drew(widgets: 2, publicationTick: 3).ToJson()).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(json.GetProperty("screen").GetString(), Is.EqualTo("samplescreen:main"));
            Assert.That(json.GetProperty("widgets").GetInt32(), Is.EqualTo(2));
            Assert.That(json.GetProperty("publicationTick").GetInt64(), Is.EqualTo(3));
            Assert.That(json.GetProperty("requestedTick").GetInt64(), Is.Zero);
            Assert.That(json.GetProperty("frames").GetInt32(), Is.EqualTo(4));
            Assert.That(json.GetProperty("capture").GetString(), Is.EqualTo("screen.png"));
            Assert.That(
                json.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Is.EqualTo(ThePacksLoaded));
            Assert.That(json.GetProperty("host").GetProperty("hostFrame").GetInt64(), Is.EqualTo(4));
        });
    }

    /// <summary>
    /// What the frame's text drawing did, as the engine's own writer puts it: an agent looking at a picture
    /// with no words in it reads here whether the glyphs were never asked for, never rasterized or never
    /// carried to the GPU (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void ToJson_OfARunThatDrewTheScreen_CarriesWhatItsTextDrawingDid()
    {
        var json = JsonDocument.Parse(Drew(widgets: 2, publicationTick: 3).ToJson()).RootElement;

        var text = json.GetProperty("text");
        Assert.Multiple(() =>
        {
            Assert.That(text.GetProperty("glyphsDrawn").GetInt32(), Is.EqualTo(GlyphsOnTheScreen));
            Assert.That(text.GetProperty("glyphsPending").GetInt32(), Is.Zero);
            Assert.That(text.GetProperty("pagesWaitingForTheGpu").GetInt32(), Is.Zero);
            Assert.That(text.GetProperty("atlas").GetProperty("glyphsCached").GetInt32(), Is.EqualTo(Cached));
        });
    }

    [Test]
    public void ToJson_OfARunBeforeAnyPublicationArrived_NamesNoTick()
    {
        var json = JsonDocument.Parse(Drew(widgets: 2, publicationTick: null).ToJson()).RootElement;

        Assert.That(json.GetProperty("publicationTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [TestCase(2, 0L, true, TestName = "Complete_OfAScreenWithWidgetsShowingTheTickAsked_IsTrue")]
    [TestCase(1, 0L, false, TestName = "Complete_OfAScreenThatOpenedWithNoWidgetsOfItsOwn_IsFalse")]
    [TestCase(2, null, false, TestName = "Complete_OfARunNoPublicationReached_IsFalse")]
    public void Complete_SaysWhetherTheRunDrewTheScreenItWasAskedFor(int widgets, long? tick, bool complete)
    {
        Assert.That(Drew(widgets, tick).Complete, Is.EqualTo(complete));
    }

    /// <summary>
    /// A screen whose words are missing is not the screen that was asked for, whatever its widgets say: a run
    /// that wrote its picture anyway would leave a wordless reference behind and call it the screen
    /// (work/m5-sample-screen/goal.md, T11).
    /// </summary>
    [TestCase(0, 0, 0, TestName = "Complete_OfAFrameThatDrewNoGlyphAtAll_IsFalse")]
    [TestCase(GlyphsOnTheScreen, 7, 0, TestName = "Complete_OfAFrameStillWaitingForGlyphsItAskedFor_IsFalse")]
    [TestCase(GlyphsOnTheScreen, 0, 1, TestName = "Complete_OfAFrameWithAPageStillOnItsWayToTheGpu_IsFalse")]
    public void Complete_OfARunWhoseGlyphsDidNotAllReachThePicture_IsFalse(int drawn, int pending, int waiting)
    {
        var report = Drew(widgets: 2, publicationTick: 0, Text(drawn, pending, waiting));

        Assert.That(report.Complete, Is.False);
    }

    /// <summary>
    /// And what it says it got as far as, which is the line whoever started the run is given: a screen with
    /// every widget on it and none of its words would otherwise read as a run that simply came up short of
    /// its tick.
    /// </summary>
    [Test]
    public void WhatItDrewInstead_OfARunWhoseWordsNeverArrived_NamesTheGlyphsItIsWaitingFor()
    {
        var report = Drew(widgets: 2, publicationTick: 0, Text(drawn: 4, pending: 7, waiting: 1));

        Assert.That(
            report.WhatItDrewInstead,
            Does.Contain("drew 4 glyphs")
                .And.Contain("waiting for 7")
                .And.Contain("1 of its atlas pages had not reached the GPU"));
    }

    /// <summary>How many glyphs a settled frame of the screen drew, which the report carries through.</summary>
    private const int GlyphsOnTheScreen = 123;

    /// <summary>How many glyphs its atlas holds, which the atlas's own numbers carry through beside them.</summary>
    private const int Cached = 40;

    // What a frame's text drawing did, as the drawer reports it. The atlas's own numbers go through
    // unchanged, so a case here names only the three the run is judged on.
    private static TextFrameReport Text(int drawn, int pending, int waiting) =>
        new(drawn,
            pending,
            waiting,
            new AtlasStatistics(
                Pages: 1,
                FractionUsed: 0.25,
                GlyphsCached: Cached,
                RasterizedThisFrame: 0,
                Pending: pending,
                Evicted: 0,
                Refills: 0),
            AtlasPages: default);

    private static SampleScreenReport Drew(
        int widgets, long? publicationTick, TextFrameReport? text = null) =>
        new(
            ContentRoot: "beside-the-program",
            Packs: ["economicon.ui", "samplescreen"],
            Variant: "base",
            Screen: "samplescreen:main",
            Widgets: widgets,
            Capture: "screen.png",
            Width: 320,
            Height: 180,
            Scale: "1/1",
            TakesTheWindowsInput: false,
            Frames: 4,
            RequestedTick: 0,
            PublicationTick: publicationTick,
            GpuBackend: "direct3d12",
            Host: HostReport,
            Ui: UiReport,
            Text: text ?? Text(GlyphsOnTheScreen, pending: 0, waiting: 0));
}
