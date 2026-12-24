// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Warming the glyphs of a new look and wording while the old one is still drawn (goal work/m5-themes-text,
/// T6): the glyphs on screen stay in the atlas while an atlas with room for both sets is warmed, and a set
/// the atlas has no room for refills it, which the switch survives inside the frames it is allowed.
/// </summary>
public class PresentationSwitchWarmingTests
{
    private const int Size = 16;
    private const int MostFrames = 60;

    /// <summary>A page with room for both the old set and the new one, so no warming needs a refill.</summary>
    private const int RoomyPage = 256;

    /// <summary>A page with room for the dark theme's five sizes of the wide language, several hundred glyphs.</summary>
    private const int LargePage = 1024;

    /// <summary>
    /// A page the many-charactered language's glyphs cannot all fit on beside what is drawn, so warming it
    /// empties the atlas again and again and the switch ends at the bound instead.
    /// </summary>
    private const int CrampedPage = 64;

    [Test]
    public void Advance_WarmingANewFontWithRoomForIt_LeavesTheGlyphsOnScreenWhereTheyAre()
    {
        using var scene = Scene(RoomyPage);
        FirstSwitch(scene, SwitchScene.Plain, "en");
        DrawUntilItIsAllThere(scene, SwitchDefs.BodyFont, "abc");

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Dark), "xx"), UiScale.One);
        scene.WaitForTheLoad();
        var drawn = DrawnWhileItWarms(scene, SwitchDefs.BodyFont, "abc");

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.Not.Empty, "the warming took a frame of its own");
            Assert.That(drawn, Has.All.EqualTo("abc".Length), "every frame drew the whole line");
            Assert.That(scene.Switching.Refills, Is.Zero, "nothing on screen was thrown out to warm the set");
        });
    }

    [Test]
    public void Advance_AWarmingTheAtlasHasNoRoomFor_GoesAheadAfterTheFramesItIsAllowed()
    {
        using var written = new MemoryStream();
        using var scene = Scene(CrampedPage, written, mostFramesAWarmingTakes: 6);
        FirstSwitch(scene, SwitchScene.Plain, "en");

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Dark), "yy"), UiScale.One);
        scene.WaitForTheLoad();
        var frames = scene.FramesUntilItSwitches(MostFrames, () => scene.Drawn(SwitchDefs.BodyFont, Size, "abc"));

        Assert.Multiple(() =>
        {
            Assert.That(scene.Switching.GlyphsToWarm, Is.GreaterThan(60), "a language of many characters");
            Assert.That(frames, Is.EqualTo(6), "it went ahead at the bound, not a frame later");
            Assert.That(scene.Switching.GlyphsWarmed, Is.LessThan(scene.Switching.GlyphsToWarm));
            Assert.That(scene.Switching.Refills, Is.GreaterThan(0), "the atlas was emptied for it");
            Assert.That(scene.Switching.InUse!.Language, Is.EqualTo("yy"), "the new set is in use all the same");
        });

        // The table draws its own short line of the new wording, which is what a switch has to leave working.
        var there = DrawUntilItIsAllThere(scene, SwitchDefs.DisplayFont, SwitchDefs.WideLine);

        scene.Log.Flush();
        var line = LoggedLines.Of(written)
            .Single(each => each.Contains("Warming ran out of frames", StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(there, Is.GreaterThan(0), "the line came back within a few frames of the switch");
            Assert.That(line, Does.Contain("after 6"));
        });
    }

    [Test]
    public void Advance_ASwitchThatFinished_LeavesTheNewWordingsGlyphsAllThere()
    {
        using var scene = Scene(RoomyPage);
        FirstSwitch(scene, SwitchScene.Plain, "en");

        FirstSwitch(scene, SwitchScene.Dark, "yy");
        var there = 0;
        scene.Frame(() => there = scene.Drawn(SwitchDefs.DisplayFont, Size, SwitchDefs.WideLine));

        Assert.Multiple(() =>
        {
            Assert.That(scene.Switching.GlyphsWarmed, Is.EqualTo(scene.Switching.GlyphsToWarm));
            Assert.That(scene.Switching.Refills, Is.Zero);
            Assert.That(
                there,
                Is.EqualTo(SwitchDefs.WideLine.Length),
                "the first frame of the new look draws its line whole");
        });
    }

    [Test]
    public void Advance_AStyleWhoseFontCannotBeRead_WarmsNothingForItAndStillSwitches()
    {
        using var scene = new SwitchScene(
            SwitchDefs.Themes,
            SwitchDefs.Texts,
            SwitchDefs.FontsWithNoDisplayFace(),
            pageSize: RoomyPage,
            mostFramesAWarmingTakes: 4);
        FirstSwitch(scene, SwitchScene.Plain, "en");

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Dark), "xx"), UiScale.One);
        scene.WaitForTheLoad();
        var frames = scene.FramesUntilItSwitches(MostFrames);

        Assert.Multiple(() =>
        {
            Assert.That(scene.Switching.GlyphsToWarm, Is.EqualTo(6), "the two languages' six characters");
            Assert.That(scene.Switching.GlyphsWarmed, Is.Zero, "a font with no face has nothing to warm");
            Assert.That(frames, Is.EqualTo(4), "it went ahead at the bound rather than waiting for good");
            Assert.That(scene.Switching.InUse!.Theme.Theme.ToString(), Is.EqualTo(SwitchScene.Dark));
        });
    }

    [Test]
    public void Advance_ASwitchToARealFontOfManyCharacters_LeavesTheTableDrawingAcrossAnAtlasRefill()
    {
        // A real TrueType face, so the glyphs the warming asks for are the sizes a font file really gives and
        // the page really runs out of room (goal work/m5-themes-text, *Risks*: glyph refills during a switch).
        using var scene = new SwitchScene(
            SwitchDefs.Themes,
            SwitchDefs.Texts,
            [(SwitchScene.Body, new BoxFontFace()), (SwitchScene.Display, TrueTypeFonts.Read(TestFonts.Syncopate()))],
            pageSize: CrampedPage,
            mostFramesAWarmingTakes: 8);
        FirstSwitch(scene, SwitchScene.Plain, "en");
        DrawUntilItIsAllThere(scene, SwitchDefs.BodyFont, "abc");

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Dark), "yy"), UiScale.One);
        scene.WaitForTheLoad();
        var frames = scene.FramesUntilItSwitches(
            MostFrames, () => scene.Drawn(SwitchDefs.BodyFont, Size, "abc"));

        Assert.Multiple(() =>
        {
            Assert.That(scene.Switching.GlyphsToWarm, Is.GreaterThan(60), "a language of many characters");
            Assert.That(frames, Is.GreaterThan(1), "the warming ran over frames of its own");
            Assert.That(scene.Switching.Refills, Is.GreaterThan(0), "the page ran out of room for them");
            Assert.That(scene.Switching.InUse!.Language, Is.EqualTo("yy"));
        });

        // What the table shows in the new wording: it comes back within a few frames, never blank for good.
        var there = DrawUntilItIsAllThere(scene, SwitchDefs.DisplayFont, SwitchDefs.WideLine);

        Assert.That(there, Is.GreaterThan(0));
    }

    [Test]
    public void Advance_ASetLargerThanOneFramesShare_SpreadsItOverFramesAndKeepsTheLineOnScreen()
    {
        // Five sizes over the wide language's characters come to more glyphs than a warming frame may ask
        // for, so the set is warmed over several frames and the drawing keeps its own share of the intake.
        using var scene = Scene(LargePage);
        FirstSwitch(scene, SwitchScene.Plain, "en");
        DrawUntilItIsAllThere(scene, SwitchDefs.BodyFont, "abc");

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchDefs.ManySizes), "yy"), UiScale.One);
        scene.WaitForTheLoad();
        var drawn = DrawnWhileItWarms(scene, SwitchDefs.BodyFont, "abc");

        Assert.Multiple(() =>
        {
            Assert.That(scene.Switching.GlyphsToWarm, Is.GreaterThan(256), "more than one frame may ask for");
            Assert.That(drawn.Count, Is.GreaterThan(1), "the warming took more than one frame");
            Assert.That(drawn, Has.All.EqualTo("abc".Length), "and every frame of it drew the line whole");
            Assert.That(scene.Switching.GlyphsWarmed, Is.EqualTo(scene.Switching.GlyphsToWarm));
        });
    }

    [Test]
    public void Advance_FramesDrawnWhileTheLoadStillRuns_DoNotCountAgainstTheFramesAWarmingIsAllowed()
    {
        // The bound is the warming's, not the whole switch's: a load slower than it would otherwise reach the
        // first warming frame with the budget spent and publish a set with none of its glyphs warmed.
        using var scene = Scene(RoomyPage, mostFramesAWarmingTakes: 5);
        FirstSwitch(scene, SwitchScene.Plain, "en");
        var load = scene.Content.Switching(new NamespacedId(SwitchScene.Dark), "xx");
        using var held = new ManualResetEventSlim(initialState: false);
        scene.Switching.Begin(
            faults =>
            {
                held.Wait();
                return load(faults);
            },
            UiScale.One);
        var duringTheLoad = scene.FramesUntilItSwitches(5);

        held.Set();
        scene.WaitForTheLoad();
        var warming = scene.FramesUntilItSwitches(MostFrames);

        Assert.Multiple(() =>
        {
            Assert.That(duringTheLoad, Is.Zero, "no frame of the load put a set in use");
            Assert.That(warming, Is.GreaterThan(0), "the switch still finished");
            Assert.That(
                scene.Switching.GlyphsWarmed,
                Is.EqualTo(scene.Switching.GlyphsToWarm),
                "every glyph of the new set was warmed before it came into use");
            Assert.That(
                scene.Switching.FramesTaken,
                Is.EqualTo(5 + warming),
                "the frames the whole switch took are counted and reported as before");
        });
    }

    private static SwitchScene Scene(int pageSize, Stream? lines = null, int mostFramesAWarmingTakes = MostFrames) =>
        new(
            SwitchDefs.Themes,
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            lines,
            pageSize,
            mostFramesAWarmingTakes);

    private static void FirstSwitch(SwitchScene scene, string theme, string language)
    {
        scene.Switching.Begin(scene.Content.Switching(new NamespacedId(theme), language), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(
            scene.FramesUntilItSwitches(MostFrames),
            Is.GreaterThan(0),
            FormattableString.Invariant($"the switch to {theme} and {language} finished"));
    }

    // Drives frames until every glyph of the line is in the atlas, and answers how many frames that took.
    private static int DrawUntilItIsAllThere(SwitchScene scene, int font, string line)
    {
        for (var frame = 1; frame <= MostFrames; frame++)
        {
            var there = 0;
            scene.Frame(() => there = scene.Drawn(font, Size, line));
            if (there == line.Length)
            {
                return frame;
            }
        }

        Assert.Fail(FormattableString.Invariant($"'{line}' never all arrived in font {font}."));
        return 0;
    }

    // How much of the line each frame of the warming drew, up to the frame the switch swapped in.
    private static List<int> DrawnWhileItWarms(SwitchScene scene, int font, string line)
    {
        var drawn = new List<int>();
        for (var frame = 1; frame <= MostFrames; frame++)
        {
            var there = 0;
            if (scene.Frame(() => there = scene.Drawn(font, Size, line)))
            {
                return drawn;
            }

            drawn.Add(there);
        }

        Assert.Fail("the switch never finished.");
        return drawn;
    }
}
