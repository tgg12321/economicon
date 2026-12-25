// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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

    private static readonly string[] ThePackLoaded = ["samplescreen"];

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
                Is.EqualTo(ThePackLoaded));
            Assert.That(json.GetProperty("host").GetProperty("hostFrame").GetInt64(), Is.EqualTo(4));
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

    private static SampleScreenReport Drew(int widgets, long? publicationTick) =>
        new(
            ContentRoot: "beside-the-program",
            Packs: ["samplescreen"],
            Screen: "samplescreen:main",
            Widgets: widgets,
            Capture: "screen.png",
            Width: 320,
            Height: 180,
            Scale: "1/1",
            Frames: 4,
            RequestedTick: 0,
            PublicationTick: publicationTick,
            GpuBackend: "direct3d12",
            Host: HostReport,
            Ui: UiReport);
}
