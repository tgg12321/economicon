// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Render;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools restyled by a pack that carries no code at all: a data mod loaded beside the engine's own tools
/// pack patches one style of their theme and one widget of their console, and both changes are there in the
/// tree an agent reads and in the theme the tools are drawn from. The mod reaches the load through the one
/// path the tools' own pack reaches it by, which is what a player's load order does
/// (work/m5-devtools-console/goal.md, <i>Restyled by a data mod</i>).
/// </summary>
// One process holds one SDL app, and the host these tools open over starts one.
[NonParallelizable]
public class RestyledToolsTests
{
    /// <summary>The widget whose wording the mod patches, which the tools' own pack calls "Console".</summary>
    private const string TheConsoleHeading = "economicon.devtools:console-heading";

    /// <summary>The inspector's own heading, which the mod patches exactly as it patches the console's.</summary>
    private const string TheInspectorHeading = "economicon.devtools:inspector-heading";

    /// <summary>The plots' own heading.</summary>
    private const string ThePlotsHeading = "economicon.devtools:plots-heading";

    /// <summary>The profiler's own heading.</summary>
    private const string TheProfilerHeading = "economicon.devtools:profiler-heading";

    /// <summary>What the mod reworded the console's heading to.</summary>
    private const string TheModsWording = "Console, restyled by a mod";

    /// <summary>The style of the tools' own pack that gives a heading its ink.</summary>
    private const string TheHeadingStyle = "economicon.devtools:plain-text-heading";

    /// <summary>The class the console heading carries, which that style is written for.</summary>
    private const string TheHeadingClass = "heading";

    /// <summary>The ink the mod gives a heading, which nothing in the tools' own pack uses.</summary>
    private static readonly Rgba TheModsInk = new(0xe0, 0x8a, 0x2b, 0xff);

    /// <summary>The ink the tools' own theme file gives a heading.</summary>
    private static readonly Rgba TheToolsOwnInk = new(0x9f, 0xd0, 0xf2, 0xff);

    [Test]
    public void Read_TheToolsPackAndTheDataMod_LoadWithNoFault()
    {
        var tools = LoadedTools.Read(TestPackFolder.RestyleMod);

        Assert.That(tools.Load.Errors, Is.Empty, tools.Faults());
    }

    // Each of the four tools, so a mod that reaches one of them reaches every one: the inspector, the plots
    // and the profiler are layout files of the tools' own pack beside the console's, and a data mod patches
    // them all through the same path (work/m5-inspector-profiler/plan.json, T9).
    [TestCase(TheConsoleHeading, "Console", TheModsWording)]
    [TestCase(TheInspectorHeading, "Inspector", "Inspector, restyled by a mod")]
    [TestCase(ThePlotsHeading, "Plots", "Plots, restyled by a mod")]
    [TestCase(TheProfilerHeading, "Profiler", "Profiler, restyled by a mod")]
    public void TheTree_WithTheDataModLoaded_ShowsEachToolsHeadingTheModReworded(
        string heading, string theToolsOwnWording, string theModsWording)
    {
        var reworded = TheWordingOfTheHeading(heading, TestPackFolder.RestyleMod);
        var asItShipped = TheWordingOfTheHeading(heading);

        Assert.Multiple(() =>
        {
            Assert.That(reworded, Is.EqualTo(theModsWording));
            Assert.That(asItShipped, Is.EqualTo(theToolsOwnWording), "the wording the tools' own pack gave it");
        });
    }

    [TestCase(TheConsoleHeading)]
    [TestCase(TheInspectorHeading)]
    [TestCase(ThePlotsHeading)]
    [TestCase(TheProfilerHeading)]
    public void Open_WithTheDataModLoaded_DrawsEachToolsHeadingInTheInkTheModPatchedIntoTheTheme(string heading)
    {
        var modded = TheInkOfTheHeading(heading, TestPackFolder.RestyleMod);
        var asItShipped = TheInkOfTheHeading(heading);

        Assert.Multiple(() =>
        {
            Assert.That(modded, Is.EqualTo(TheModsInk));
            Assert.That(asItShipped, Is.EqualTo(TheToolsOwnInk), "the ink the tools' own theme file gave it");
        });
    }

    [Test]
    public void TheResolvedTheme_WithTheDataModLoaded_HoldsTheInkTheModPatchedOverTheToolsOwnStyle()
    {
        using var restyled = ToolsOverTheControlApi.Open(TestPackFolder.RestyleMod);

        var (ink, style) = TheHeadingInkOf(restyled.Loaded.Themes);

        Assert.Multiple(() =>
        {
            Assert.That(ink, Is.EqualTo("#e08a2bff"));
            Assert.That(style, Is.EqualTo(TheHeadingStyle), "the style of the tools' own pack it was set on");
        });
    }

    [Test]
    public void TheResolvedTheme_WithNoDataModLoaded_HoldsTheInkTheToolsOwnThemeFileGaveAHeading()
    {
        using var plain = ToolsOverTheControlApi.Open();

        var (ink, _) = TheHeadingInkOf(plain.Loaded.Themes);

        Assert.That(ink, Is.EqualTo("#9fd0f2ff"));
    }

    // The two loads each of these tests compares are taken one after the other and never held at once: one
    // process holds one SDL app, and every host the tools open over starts one.
    private static string TheWordingOfTheHeading(string heading, params string[] mods)
    {
        using var tools = ToolsOverTheControlApi.Open(mods);
        return TheTextOf(tools.Ask("ui:tree"), heading);
    }

    private static Rgba? TheInkOfTheHeading(string heading, params string[] mods)
    {
        using var tools = ToolsOverTheControlApi.Open(mods);
        return tools.Screen.Tree.StyleOf(tools.Screen.Tree.WidgetOf(heading)).Foreground;
    }

    /// <summary>The text one widget of the tree an agent read carries, found by the ID it is driven by.</summary>
    private static string TheTextOf(string tree, string id)
    {
        using var read = JsonDocument.Parse(tree);
        TestContext.Out.WriteLine(read.RootElement.ToString());
        return read.RootElement.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(
                widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            .GetProperty("text").GetString()!;
    }

    /// <summary>
    /// The ink the tools' resolved theme draws a heading in and the style def it came from, read as an agent
    /// reads a theme with no window to look at.
    /// </summary>
    private static (string Ink, string Style) TheHeadingInkOf(ThemeLibrary themes)
    {
        using var written = new MemoryStream();
        ResolvedThemeJson.Write(themes.Resolve(ToolsScreen.Theme), written);
        using var read = JsonDocument.Parse(written.ToArray());
        TestContext.Out.WriteLine(read.RootElement.ToString());
        var ink = read.RootElement.GetProperty("styles").EnumerateArray()
            .Single(style => string.Equals(
                    style.GetProperty("widget").GetString(),
                    WidgetTree.Text.ToString(),
                    StringComparison.Ordinal)
                && string.Equals(
                    style.GetProperty("styleClass").GetString(), TheHeadingClass, StringComparison.Ordinal))
            .GetProperty("values").GetProperty("foreground");
        return (ink.GetProperty("value").GetString()!, ink.GetProperty("style").GetString()!);
    }
}
