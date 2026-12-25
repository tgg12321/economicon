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

    /// <summary>What the mod reworded that heading to.</summary>
    private const string TheModsWording = "Console, restyled by a mod";

    /// <summary>What the tools' own pack words it as, which a load without the mod still shows.</summary>
    private const string TheToolsOwnWording = "Console";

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

    [Test]
    public void TheTree_WithTheDataModLoaded_ShowsTheConsoleHeadingTheModReworded()
    {
        using var restyled = ToolsOverTheControlApi.Open(TestPackFolder.RestyleMod);

        var wording = TheTextOf(restyled.Ask("ui:tree"), TheConsoleHeading);

        Assert.That(wording, Is.EqualTo(TheModsWording));
    }

    [Test]
    public void TheTree_WithNoDataModLoaded_ShowsTheWordingTheToolsOwnPackGaveThatHeading()
    {
        using var plain = ToolsOverTheControlApi.Open();

        var wording = TheTextOf(plain.Ask("ui:tree"), TheConsoleHeading);

        Assert.That(wording, Is.EqualTo(TheToolsOwnWording));
    }

    [Test]
    public void Open_WithTheDataModLoaded_DrawsTheHeadingInTheInkTheModPatchedIntoTheTheme()
    {
        using var restyled = ToolsOverTheControlApi.Open(TestPackFolder.RestyleMod);

        var heading = restyled.Screen.Tree.WidgetOf(TheConsoleHeading);

        Assert.That(restyled.Screen.Tree.StyleOf(heading).Foreground, Is.EqualTo(TheModsInk));
    }

    [Test]
    public void Open_WithNoDataModLoaded_DrawsTheHeadingInTheInkTheToolsOwnThemeFileGaveIt()
    {
        using var plain = ToolsOverTheControlApi.Open();

        var heading = plain.Screen.Tree.WidgetOf(TheConsoleHeading);

        Assert.That(plain.Screen.Tree.StyleOf(heading).Foreground, Is.EqualTo(TheToolsOwnInk));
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
