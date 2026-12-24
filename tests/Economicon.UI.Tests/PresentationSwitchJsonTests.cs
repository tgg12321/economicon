// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What an agent can see of a switch without a window (visibility rule): which set is in use, how far the
/// switch has got, how many frames it took and what a refused load reported.
/// </summary>
public class PresentationSwitchJsonTests
{
    private const int MostFrames = 60;

    [Test]
    public void Write_BeforeAnySwitchFinished_ReportsNothingInUse()
    {
        using var scene = Scene();

        var written = Written(scene);

        Assert.Multiple(() =>
        {
            Assert.That(written.GetProperty("state").GetString(), Is.EqualTo("settled"));
            Assert.That(written.GetProperty("inUse").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(written.GetProperty("faults").GetArrayLength(), Is.Zero);
        });
    }

    [Test]
    public void Write_AfterASwitch_ReportsTheSetInUseAndWhatTheSwitchCost()
    {
        using var scene = Scene();
        SwitchTo(scene, SwitchScene.Dark, "xx");

        var written = Written(scene);

        var inUse = written.GetProperty("inUse");
        Assert.Multiple(() =>
        {
            Assert.That(written.GetProperty("state").GetString(), Is.EqualTo("settled"));
            Assert.That(inUse.GetProperty("theme").GetString(), Is.EqualTo(SwitchScene.Dark));
            Assert.That(inUse.GetProperty("language").GetString(), Is.EqualTo("xx"));
            Assert.That(inUse.GetProperty("styles").GetInt32(), Is.GreaterThan(1));
            Assert.That(written.GetProperty("framesTaken").GetInt32(), Is.GreaterThan(1));
            Assert.That(written.GetProperty("glyphsToWarm").GetInt32(), Is.EqualTo(6));
            Assert.That(written.GetProperty("glyphsWarmed").GetInt32(), Is.EqualTo(6));
            Assert.That(written.GetProperty("refills").GetInt32(), Is.Zero);
        });
    }

    [Test]
    public void Write_AfterALoadThatWasRefused_ReportsTheFaultWithItsPackFileAndLine()
    {
        using var scene = Scene();
        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchDefs.Broken), "en"), UiScale.One);
        scene.WaitForTheLoad();
        scene.Frame();

        var written = Written(scene);

        var fault = written.GetProperty("faults").EnumerateArray().Single();
        Assert.Multiple(() =>
        {
            Assert.That(written.GetProperty("state").GetString(), Is.EqualTo("refused"));
            Assert.That(written.GetProperty("inUse").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("missing-reference"));
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo(SwitchScene.Pack));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo("defs/themes.json"));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.GreaterThan(0));
        });
    }

    private static SwitchScene Scene() =>
        new(SwitchDefs.Themes, SwitchDefs.Texts, SwitchDefs.Fonts(), mostFramesAWarmingTakes: MostFrames);

    private static void SwitchTo(SwitchScene scene, string theme, string language)
    {
        scene.Switching.Begin(scene.Content.Switching(new NamespacedId(theme), language), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(1), "the switch finished");
    }

    private static JsonElement Written(SwitchScene scene)
    {
        using var output = new MemoryStream();
        PresentationSwitchJson.Write(scene.Switching, output);
        output.Position = 0;
        return JsonDocument.Parse(output).RootElement.Clone();
    }
}
