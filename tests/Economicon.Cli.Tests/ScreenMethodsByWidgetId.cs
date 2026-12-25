// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// One set of steps over the UI methods, run against every host that serves them: a windowed game host
/// started with <c>--control</c> and <c>econ serve</c> with a screen handed in. The steps read the tree, drive
/// the screen by widget ID six ways and read it again, and what they assert is the shape of each answer, so a
/// host whose answers differ from the other's in a field, a name or a refusal fails on the side that differs
/// (work/m5-ui-control/goal.md, <i>Over the control API</i>).
/// </summary>
/// <remarks>
/// Linked into the test project of each host rather than copied, so there is one set of steps and not two.
/// The methods are named as text here, not through <c>ScreenControl</c>, because each host compiles its own
/// copy of that wiring and these steps belong to neither.
/// </remarks>
internal static class ScreenMethodsByWidgetId
{
    /// <summary>A widget ID no screen of either host gives anything, so a click on it is refused by name.</summary>
    public const string NoWidgetHasThisId = "no-such-widget";

    /// <summary>What a client types into the field, and what the read after it must show there.</summary>
    public const string Typed = "ale";

    /// <summary>Which column the steps sort the table by: its prices, which are not its starting order.</summary>
    public const int PriceColumn = 1;

    // One notch away from the player, which moves a page's content back towards its top by one wheel step of
    // whatever the scrolling widget's own style says a step is.
    private const int OneNotch = -1;

    /// <summary>Answers one UI method, as the host under test is reached: the method's own result as JSON.</summary>
    internal delegate string Answering(string method, string? arguments);

    /// <summary>
    /// The widgets the steps reach, which each host names in its own screen. Both screens hold the same five
    /// kinds, so the steps say the same thing about either.
    /// </summary>
    internal readonly record struct ScreenWidgets(
        string BoundButton, string DisabledButton, string Page, string Field, string Table);

    /// <summary>
    /// Runs every step against <paramref name="ask"/> and asserts the shape of each answer. Every assertion
    /// is made here, so a difference between the two hosts shows as the same failing step on both.
    /// </summary>
    internal static void AnswerTheSameShapes(Answering ask, ScreenWidgets widgets)
    {
        ArgumentNullException.ThrowIfNull(ask);

        using var first = JsonDocument.Parse(ask("ui:tree", null));
        var clicked = TheInput(ask, "ui:click", widgets.BoundButton);
        var refusedAsDisabled = TheInput(ask, "ui:click", widgets.DisabledButton);
        var refusedByName = TheInput(ask, "ui:click", NoWidgetHasThisId);
        var scrolled = TheInput(
            ask, "ui:scroll", widgets.Page, $$"""{"widget":"{{widgets.Page}}","notches":{{OneNotch}}}""");
        var sorted = TheInput(
            ask, "ui:sort", widgets.Table, $$"""{"widget":"{{widgets.Table}}","column":{{PriceColumn}}}""");

        // The keyboard goes last, because a sort presses the table's header and so takes the keyboard with
        // it: the read after these says the field is holding it, which is what typing into it leaves.
        var focused = TheInput(ask, "ui:focus", widgets.Field);
        var typed = TheInput(ask, "ui:type", widgets.Field, $$"""{"widget":"{{widgets.Field}}","text":"{{Typed}}"}""");
        using var second = JsonDocument.Parse(ask("ui:tree", null));
        using var onePage = JsonDocument.Parse(ask("ui:tree", """{"from":1,"limit":1}"""));

        TestContext.Out.WriteLine(first.RootElement.ToString());
        TestContext.Out.WriteLine(second.RootElement.ToString());
        Assert.Multiple(() =>
        {
            TheTreeHoldsTheScreen(first.RootElement, widgets);
            Assert.That(Refusal(clicked), Is.EqualTo("none"), "the click on the bound button");
            Assert.That(Widget(clicked), Is.EqualTo(widgets.BoundButton), "the widget the click named");
            Assert.That(Refusal(refusedAsDisabled), Is.EqualTo("disabled"), "a click on a widget turned off");
            Assert.That(Refusal(refusedByName), Is.EqualTo("noSuchWidget"), "a click on a widget nothing has");
            Assert.That(Refusal(scrolled), Is.EqualTo("none"), "the scroll");
            Assert.That(Refusal(sorted), Is.EqualTo("none"), "the sort");
            Assert.That(Refusal(focused), Is.EqualTo("none"), "the focus move");
            Assert.That(Refusal(typed), Is.EqualTo("none"), "the typing");

            // Every input shows in the tree read after the frame that applied it, which is the whole of how
            // an agent sees what it did.
            Assert.That(
                second.RootElement.GetProperty("frame").GetInt64(),
                Is.GreaterThan(first.RootElement.GetProperty("frame").GetInt64()),
                "the frame the second read was taken at");
            Assert.That(
                WidgetNamed(second.RootElement, widgets.Field).GetProperty("text").GetString(),
                Is.EqualTo(Typed),
                "the text the field holds");
            Assert.That(
                WidgetNamed(second.RootElement, widgets.Field).GetProperty("focused").GetBoolean(),
                Is.True,
                "the field holding the keyboard");
            Assert.That(
                State(WidgetNamed(second.RootElement, widgets.Page), "scrollOffset").GetInt32(),
                Is.GreaterThan(0),
                "how far the page scrolled");
            Assert.That(
                State(WidgetNamed(second.RootElement, widgets.Table), "sortedColumn").GetInt32(),
                Is.EqualTo(PriceColumn),
                "the column the table is sorted by");

            // Bounded output with a way to page it (.claude/rules/visibility.md), the same on both hosts.
            Assert.That(onePage.RootElement.GetProperty("widgets").GetArrayLength(), Is.EqualTo(1));
            Assert.That(onePage.RootElement.GetProperty("from").GetInt32(), Is.EqualTo(1));
            Assert.That(onePage.RootElement.GetProperty("next").GetInt32(), Is.EqualTo(2));
        });
    }

    // What a read of the whole screen says about it, field by field: the page it is, the widgets on it, and
    // the rows the table carries with how many it holds.
    private static void TheTreeHoldsTheScreen(JsonElement tree, ScreenWidgets widgets)
    {
        Assert.That(tree.GetProperty("frame").GetInt64(), Is.GreaterThan(0), "the frame it was taken at");
        Assert.That(tree.GetProperty("from").GetInt32(), Is.Zero, "the widget the page starts at");
        Assert.That(tree.GetProperty("limit").GetInt32(), Is.GreaterThan(0), "how many it may answer");
        Assert.That(
            tree.GetProperty("widgets").EnumerateArray().Select(widget => widget.GetProperty("id").GetString()),
            Is.SupersetOf(
            [
                widgets.BoundButton, widgets.DisabledButton, widgets.Page, widgets.Field, widgets.Table,
            ]),
            "the widgets of the screen, by ID");
        Assert.That(
            tree.GetProperty("total").GetInt32(),
            Is.GreaterThanOrEqualTo(tree.GetProperty("widgets").GetArrayLength()),
            "how many widgets there are in all");

        var button = WidgetNamed(tree, widgets.BoundButton);
        Assert.That(button.GetProperty("kind").GetString(), Is.EqualTo("engine:button"));
        Assert.That(button.GetProperty("bounds").GetProperty("width").GetInt32(), Is.GreaterThan(0));
        Assert.That(button.GetProperty("pixelBounds").GetProperty("width").GetInt32(), Is.GreaterThan(0));
        Assert.That(button.GetProperty("shown").GetBoolean(), Is.True);
        Assert.That(button.GetProperty("disabled").GetBoolean(), Is.False);
        Assert.That(State(button, "pressed").GetBoolean(), Is.False, "the state the button's own kind reports");
        Assert.That(
            WidgetNamed(tree, widgets.DisabledButton).GetProperty("disabled").GetBoolean(),
            Is.True,
            "the button that is turned off");

        var rows = WidgetNamed(tree, widgets.Table).GetProperty("rows");
        Assert.That(rows.GetProperty("total").GetInt32(), Is.GreaterThan(rows.GetProperty("rows").GetArrayLength()),
            "a table holding more rows than it shows");
        Assert.That(rows.GetProperty("rows")[0].GetProperty("cells").GetArrayLength(), Is.EqualTo(2));
        Assert.That(rows.GetProperty("next").GetInt32(), Is.GreaterThan(0), "where the next page of rows starts");
    }

    private static JsonElement TheInput(Answering ask, string method, string widget, string? arguments = null)
    {
        using var answered = JsonDocument.Parse(ask(method, arguments ?? $$"""{"widget":"{{widget}}"}"""));
        return answered.RootElement.Clone();
    }

    private static string? Refusal(JsonElement answer) => answer.GetProperty("refusal").GetString();

    private static string? Widget(JsonElement answer) => answer.GetProperty("widget").GetString();

    private static JsonElement State(JsonElement widget, string field) =>
        widget.GetProperty("state").GetProperty(field);

    private static JsonElement WidgetNamed(JsonElement tree, string id) =>
        tree.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal));
}
