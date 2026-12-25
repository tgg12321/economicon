// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What the tools show of an edit a reload refused: the pack, the file and the line of the mistake, in a
/// widget of their own pack bound to a value of their own view model, while the content the game is drawing
/// stays exactly as it was; and nothing at all once a reload that succeeded cleared it
/// (work/m5-mod-dev-mode/goal.md, <i>Done when</i>, "A mistake is safe"). The message is read here the way an
/// agent reads it, out of the tree the control API answers with.
/// </summary>
// One process holds one SDL app, and the host these tools open over starts one.
[NonParallelizable]
public class ToolsReloadFaultTests
{
    /// <summary>The widget of the tools' own pack the message is shown in.</summary>
    private const string TheFaultWidget = "economicon.devtools:reload-fault";

    /// <summary>The widget whose wording says which layout the tools are built from.</summary>
    private const string TheConsoleHeading = "economicon.devtools:console-heading";

    /// <summary>What the tools' own pack words that heading as, before any mod patches it.</summary>
    private const string TheToolsOwnWording = "Console";

    /// <summary>The class the restyle mod gives the message, which that mod's own ink is written for.</summary>
    private const string TheHeadingClass = "heading";

    private const string TheReason = "'#not-a-colour' is no colour";

    [Test]
    public void ShowWhatAReloadReported_AFaultOfARefusedRead_ShowsItsPackFileAndLineAndLeavesTheToolsAsTheyWere()
    {
        using var tools = ToolsOverTheControlApi.Open();

        var moved = tools.Screen.ShowWhatAReloadReported(TheFaultOfAReadThatWasRefused());
        var tree = tools.Ask("ui:tree");

        Assert.Multiple(() =>
        {
            Assert.That(moved, Is.True, "the message the tools show moved");
            Assert.That(
                TheTextOf(tree, TheFaultWidget),
                Is.EqualTo($"economicon.devtools/defs/theme.json:12:34: field-out-of-range: {TheReason}"));
            Assert.That(
                TheTextOf(tree, TheConsoleHeading),
                Is.EqualTo(TheToolsOwnWording),
                "and the tools go on showing the layout that was in use");
        });
    }

    [Test]
    public void ShowWhatAReloadReported_NothingWrongAfterAFault_ClearsTheMessage()
    {
        using var tools = ToolsOverTheControlApi.Open();
        Assert.That(tools.Screen.ShowWhatAReloadReported(TheFaultOfAReadThatWasRefused()), Is.True);
        Assert.That(TheTextOf(tools.Ask("ui:tree"), TheFaultWidget), Is.Not.Empty, "the mistake is on show");

        var moved = tools.Screen.ShowWhatAReloadReported(null);
        var tree = tools.Ask("ui:tree");

        Assert.Multiple(() =>
        {
            Assert.That(moved, Is.True, "a reload that succeeded cleared it");
            Assert.That(TheTextOf(tree, TheFaultWidget), Is.Empty);
        });
    }

    [Test]
    public void ShowWhatAReloadReported_TheSameFaultAgain_LeavesTheMessageAsItIsAndSaysNothingMoved()
    {
        using var tools = ToolsOverTheControlApi.Open();
        var fault = TheFaultOfAReadThatWasRefused();
        Assert.That(tools.Screen.ShowWhatAReloadReported(fault), Is.True);

        var moved = tools.Screen.ShowWhatAReloadReported(fault);

        Assert.Multiple(() =>
        {
            Assert.That(moved, Is.False);
            Assert.That(TheTextOf(tools.Ask("ui:tree"), TheFaultWidget), Does.Contain(TheReason));
        });
    }

    [Test]
    public void ShowWhatAReloadReported_WithADataModLoaded_ShowsTheMessageInTheWidgetThatModRestyled()
    {
        using var tools = ToolsOverTheControlApi.Open(TestPackFolder.RestyleMod);

        tools.Screen.ShowWhatAReloadReported(TheFaultOfAReadThatWasRefused());
        var tree = tools.Ask("ui:tree");

        var widget = tools.Screen.Tree.WidgetOf(TheFaultWidget);
        Assert.Multiple(() =>
        {
            Assert.That(TheTextOf(tree, TheFaultWidget), Does.Contain(TheReason));
            Assert.That(
                tools.Screen.Tree.StyleClassOf(widget),
                Is.EqualTo(TheHeadingClass),
                "a mod restyles the message as it restyles any other widget of theirs");
        });
    }

    // What a reload of the tools' own pack reports when a modder saves a colour that is no colour: the pack,
    // the file, the line and the reason, as a content load gives them.
    private static ContentError TheFaultOfAReadThatWasRefused() =>
        new(
            ContentErrorKind.FieldOutOfRange,
            ContentStage.Binding,
            new ContentLocation("economicon.devtools", "defs/theme.json", 12, 34),
            TheReason);

    private static string TheTextOf(string tree, string id)
    {
        using var read = JsonDocument.Parse(tree);
        return read.RootElement.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(
                widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            .GetProperty("text").GetString()!;
    }
}
