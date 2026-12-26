// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What an agent can see of a game's reloads without a window (visibility rule): how many saves were seen,
/// how many reads were run, how many reached the screen, what the last refused read reported with its pack,
/// file and line, and which look and wording are in use while a mistake stands.
/// </summary>
public class PresentationReloadJsonTests
{
    private const int MostFrames = 60;

    private static readonly NamespacedId Plain = new(SwitchScene.Plain);

    private static Rgba TheColourItWasLoadedWith => new(16, 24, 32, 255);

    private static Rgba TheColourItWasSavedWith => new(200, 60, 40, 255);

    [Test]
    public void Write_WithNothingSavedYet_ReportsNoReloadAndNoFault()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);

        var written = Written(reload);

        Assert.Multiple(() =>
        {
            Assert.That(written.GetProperty("savesSeen").GetInt32(), Is.Zero);
            Assert.That(written.GetProperty("reads").GetInt32(), Is.Zero);
            Assert.That(written.GetProperty("reloads").GetInt32(), Is.Zero);
            Assert.That(written.GetProperty("fault").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                written.GetProperty("inUse").GetProperty("theme").GetString(),
                Is.EqualTo(SwitchScene.Plain));
        });
    }

    [Test]
    public void Write_AfterASaveReachedTheScreen_CountsTheReload()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the save reached the screen");
        reload.TakeWhatTheReadLeft();

        var written = Written(reload);

        Assert.Multiple(() =>
        {
            Assert.That(written.GetProperty("savesSeen").GetInt32(), Is.EqualTo(1));
            Assert.That(written.GetProperty("reads").GetInt32(), Is.EqualTo(1));
            Assert.That(written.GetProperty("reloads").GetInt32(), Is.EqualTo(1));
            Assert.That(written.GetProperty("fault").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Write_AfterASaveWithAMistakeInIt_ReportsThePackFileAndLineAndTheContentStillInUse()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        scene.Save("defs/themes.json", ReloadDefs.ThemesWithABackgroundOf("#not-a-colour"));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.Frame(), Is.False, "the read was refused");
        reload.TakeWhatTheReadLeft();

        var written = Written(reload);

        var fault = written.GetProperty("fault");
        Assert.Multiple(() =>
        {
            Assert.That(written.GetProperty("reads").GetInt32(), Is.EqualTo(1));
            Assert.That(written.GetProperty("reloads").GetInt32(), Is.Zero);
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo(SwitchScene.Pack));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo("defs/themes.json"));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.GreaterThan(0));
            Assert.That(fault.GetProperty("message").GetString(), Does.Contain("not-a-colour"));
            Assert.That(
                written.GetProperty("inUse").GetProperty("language").GetString(),
                Is.EqualTo("en"),
                "and the content the mistake was refused in favour of is still in use");
        });
    }

    private static SwitchScene Scene() =>
        new(
            ReloadDefs.ThemesColoured(TheColourItWasLoadedWith),
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            mostFramesAWarmingTakes: MostFrames);

    private static PresentationReload FirstLookOf(SwitchScene scene)
    {
        scene.Switching.Begin(scene.Content.Switching(Plain, "en"), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the first look is in use");
        return scene.Reloading();
    }

    private static JsonElement Written(PresentationReload reload)
    {
        using var output = new MemoryStream();
        PresentationReloadJson.Write(reload, output);
        output.Position = 0;
        return JsonDocument.Parse(output).RootElement.Clone();
    }
}
