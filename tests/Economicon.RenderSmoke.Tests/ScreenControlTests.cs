// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

/// <summary>
/// The UI methods a windowed host answers: the tree read as JSON, and a click, a focus move, typed text, an
/// editing action, a scroll and a sort asked for by widget ID, each against a real host drawing real frames.
/// Every answer here is written off the thread that draws, and every input shows in the tree read after it.
/// </summary>
// The method tests run a real host, and SDL's state is process-wide: one App may exist at a time, so this
// fixture never runs beside another.
[NonParallelizable]
public sealed class ScreenControlTests
{
    private static readonly string[] TheNamesAScreenAnswers =
        ["ui:tree", "ui:click", "ui:focus", "ui:navigate", "ui:edit", "ui:type", "ui:scroll", "ui:sort"];

    /// <summary>The first two rows of the table as it starts, and as its price column sorts it.</summary>
    private static readonly string[] AsTheTableStarts = ["cloth", "ale"];
    private static readonly string[] BySmallestPrice = ["iron", "cloth"];

    [Test]
    public void MethodsFor_NamesOnlyWhatTheShippedClientAlreadyAsksFor()
    {
        using var run = new DrivenScreenRun();

        Assert.That(run.Methods.Select(method => method.Name), Is.EqualTo(TheNamesAScreenAnswers));
    }

    [Test]
    public void Tree_AnswersTheScreenTheRunIsShowingWithEveryWidgetOfIt()
    {
        using var run = new DrivenScreenRun();

        var tree = JsonDocument.Parse(Answer(run, ScreenControl.Tree)).RootElement;

        TestContext.Out.WriteLine(tree.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(
                tree.GetProperty("widgets").EnumerateArray().Select(widget => widget.GetProperty("id").GetString()),
                Is.SupersetOf(
                [
                    CheckScreen.OrderButton, CheckScreen.LockedButton, CheckScreen.Page, CheckScreen.Field,
                    CheckScreen.Table,
                ]));
            Assert.That(tree.GetProperty("frame").GetInt64(), Is.GreaterThan(0), "the frame it was taken at");
            Assert.That(tree.GetProperty("total").GetInt32(), Is.EqualTo(8), "the screen and every widget on it");
            Assert.That(tree.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null), "a page that holds all");
        });
    }

    [Test]
    public void Tree_PagedToOneWidget_AnswersThatOneAndWhereTheNextPageStarts()
    {
        using var run = new DrivenScreenRun();

        var page = JsonDocument.Parse(Answer(run, ScreenControl.Tree, """{"from":1,"limit":1}""")).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(page.GetProperty("widgets").GetArrayLength(), Is.EqualTo(1));
            Assert.That(page.GetProperty("from").GetInt32(), Is.EqualTo(1));
            Assert.That(page.GetProperty("next").GetInt32(), Is.EqualTo(2));
        });
    }

    [Test]
    public void Tree_OfATable_HoldsTheRowsItShowsAndHowManyItHolds()
    {
        using var run = new DrivenScreenRun();

        var rows = WidgetNamed(Answer(run, ScreenControl.Tree), CheckScreen.Table).GetProperty("rows");

        Assert.Multiple(() =>
        {
            Assert.That(rows.GetProperty("total").GetInt32(), Is.EqualTo(3), "the rows the table holds");
            Assert.That(
                rows.GetProperty("rows").EnumerateArray()
                    .Select(row => row.GetProperty("cells")[0].GetString()),
                Is.EqualTo(AsTheTableStarts).AsCollection,
                "the rows it shows");
        });
    }

    /// <summary>
    /// The read is written on a thread of its own while the host goes on drawing: a request answered on the
    /// thread that draws would be waiting for a frame that cannot come until it returns, which is the
    /// deadlock this pumping exists to avoid (work/m5-ui-control/progress.md, T6).
    /// </summary>
    [Test]
    public void Tree_IsWrittenOffTheThreadThatDrawsAndTheRunKeepsDrawingWhileItIs()
    {
        using var run = new DrivenScreenRun();
        var drawnBefore = run.Ticks.FramesDrawn;

        _ = Answer(run, ScreenControl.Tree);

        Assert.Multiple(() =>
        {
            Assert.That(
                run.Screen.Reads.ThreadThatWroteTheLastAnswer,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "the thread that wrote the answer");
            Assert.That(run.Ticks.FramesDrawn, Is.GreaterThan(drawnBefore), "frames drawn while it waited");
        });
    }

    /// <summary>
    /// What the goal is about end to end: a click through the control API on a button bound to a command
    /// reaches the world, and the tick that applies it leaves the run's state where it was not before. Only
    /// the command moves this world, so a hash that changed changed because of the click.
    /// </summary>
    [Test]
    public void Click_OnTheBoundButton_ShowsInTheRunsStateAfterTheTickThatAppliesIt()
    {
        using var run = new DrivenScreenRun();
        var folder = Path.Combine(Path.GetTempPath(), "econ-screen-" + Path.GetRandomFileName());
        _ = TickAnswer(run, folder, "world:pause");
        var before = StateHash(run, folder);

        var clicked = JsonDocument.Parse(
            Answer(run, ScreenControl.Click, Widget(CheckScreen.OrderButton))).RootElement;
        _ = TickAnswer(run, folder, "world:step");
        _ = TickAnswer(run, folder, "world:step");

        var after = StateHash(run, folder);
        TestContext.Out.WriteLine($"{clicked} then {before} -> {after}");
        Assert.Multiple(() =>
        {
            Assert.That(clicked.GetProperty("refusal").GetString(), Is.EqualTo("none"));
            Assert.That(run.Screen.CommandsGiven, Is.EqualTo(1), "the clicks that gave the bound command");
            Assert.That(after, Is.Not.EqualTo(before), "the run's state after the tick that applied it");
        });
    }

    [Test]
    public void Click_OnAWidgetTheScreenTurnedOff_IsRefusedByNameAndTheRunAnswersOnward()
    {
        using var run = new DrivenScreenRun();

        var refused = JsonDocument.Parse(
            Answer(run, ScreenControl.Click, Widget(CheckScreen.LockedButton))).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(refused.GetProperty("widget").GetString(), Is.EqualTo(CheckScreen.LockedButton));
            Assert.That(refused.GetProperty("refusal").GetString(), Is.EqualTo("disabled"));
            Assert.That(refused.GetProperty("frame").GetInt64(), Is.GreaterThan(0), "the frame it was applied at");

            // The run went on answering: a refusal is an answer and not the end of anything.
            Assert.That(
                JsonDocument.Parse(Answer(run, ScreenControl.Tree)).RootElement.GetProperty("total").GetInt32(),
                Is.EqualTo(8));
        });
    }

    [Test]
    public void Click_OnAnIdTheScreenDoesNotHave_IsRefusedAsNoSuchWidget()
    {
        using var run = new DrivenScreenRun();

        var refused = JsonDocument.Parse(Answer(run, ScreenControl.Click, Widget("ghost"))).RootElement;

        Assert.That(refused.GetProperty("refusal").GetString(), Is.EqualTo("noSuchWidget"));
    }

    [Test]
    public void Focus_OnTheField_ShowsAsFocusedInTheTreeReadAfterIt()
    {
        using var run = new DrivenScreenRun();

        var moved = JsonDocument.Parse(Answer(run, ScreenControl.Focus, Widget(CheckScreen.Field))).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(moved.GetProperty("refusal").GetString(), Is.EqualTo("none"));
            Assert.That(
                WidgetNamed(Answer(run, ScreenControl.Tree), CheckScreen.Field).GetProperty("focused").GetBoolean(),
                Is.True);
        });
    }

    /// <summary>
    /// Tab, as a pack binds it: the screen is asked for the navigation action and answers which widget took
    /// the keyboard, and the tree read after it shows that widget holding it. A client names the action and
    /// never a key, because which key fires it is the pack's to say (<see cref="NavigationAction"/>).
    /// </summary>
    [Test]
    public void Navigate_ToTheNextWidget_AnswersTheOneThatTookTheKeyboardAndShowsItFocused()
    {
        using var run = new DrivenScreenRun();

        var moved = JsonDocument.Parse(Answer(run, ScreenControl.Navigate, Acting(NavigationAction.FocusTheNext)))
            .RootElement;

        var answered = moved.GetProperty("widget").GetString();
        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.Not.Null, "Tab on a screen of buttons moves the keyboard onto one");
            Assert.That(moved.GetProperty("frame").GetInt64(), Is.GreaterThan(0), "the frame it fired at");
            Assert.That(
                WidgetNamed(Answer(run, ScreenControl.Tree), answered!).GetProperty("focused").GetBoolean(),
                Is.True);
        });
    }

    /// <summary>
    /// An arrow key inside the widget that holds the keyboard: the table's own rows move under it, which is
    /// the table's business and not the screen's (<see cref="NavigationAction.MoveDown"/>).
    /// </summary>
    [Test]
    public void Navigate_DownInsideTheFocusedTable_MovesItsSelectedRowInTheTreeReadAfterIt()
    {
        using var run = new DrivenScreenRun();
        _ = Answer(run, ScreenControl.Focus, Widget(CheckScreen.Table));
        var before = SelectedRow(run);

        var moved = JsonDocument.Parse(Answer(run, ScreenControl.Navigate, Acting(NavigationAction.MoveDown)))
            .RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(moved.GetProperty("widget").GetString(), Is.EqualTo(CheckScreen.Table));
            Assert.That(SelectedRow(run), Is.EqualTo(before + 1));
        });
    }

    [Test]
    public void Navigate_AnActionNoWidgetAnswers_SaysNoWidgetDidAndLeavesTheRunAnswering()
    {
        using var run = new DrivenScreenRun();

        var moved = JsonDocument.Parse(Answer(run, ScreenControl.Navigate, Acting(NavigationAction.MoveDown)))
            .RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(
                moved.GetProperty("widget").ValueKind,
                Is.EqualTo(JsonValueKind.Null),
                "nothing holds the keyboard, so nothing moved inside itself");
            Assert.That(moved.GetProperty("frame").GetInt64(), Is.GreaterThan(0), "it still reached a frame");
        });
    }

    [TestCase("not-an-id", "not an ID at all", TestName = "a word with no pack in it")]
    [TestCase("economicon.ui:fly-away", "no navigation action of this engine", TestName = "an action nothing has")]
    public void Navigate_AnActionTheEngineDoesNotHave_SaysSoAndNamesTheOnesItDoes(string named, string says)
    {
        using var run = new DrivenScreenRun();

        var refused = Assert.Throws<InvalidOperationException>(
            () => Answer(run, ScreenControl.Navigate, $$"""{"action":"{{named}}"}"""));

        Assert.That(refused!.Message, Does.Contain(named).And.Contains(says));
    }

    [Test]
    public void Navigate_GivenAWidgetRatherThanAnAction_SaysNavigationNamesNoWidget()
    {
        using var run = new DrivenScreenRun();

        var refused = Assert.Throws<InvalidOperationException>(
            () => Answer(run, ScreenControl.Navigate, Widget(CheckScreen.Table)));

        Assert.That(refused!.Message, Does.Contain("widget").And.Contains("'action'"));
    }

    [Test]
    public void Type_IntoTheField_ShowsTheTextInTheTreeReadAfterIt()
    {
        using var run = new DrivenScreenRun();

        var typed = JsonDocument.Parse(
            Answer(run, ScreenControl.Type, $$"""{"widget":"{{CheckScreen.Field}}","text":"ale"}""")).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(typed.GetProperty("refusal").GetString(), Is.EqualTo("none"));
            Assert.That(
                WidgetNamed(Answer(run, ScreenControl.Tree), CheckScreen.Field).GetProperty("text").GetString(),
                Is.EqualTo("ale"));
        });
    }

    /// <summary>
    /// Select all and then Backspace, fired at the field that holds the keyboard: the text it held is gone
    /// in the tree read after them. Without this a field driven by widget ID could only be typed into, so a
    /// typo in one left the screen unusable to anything without a keyboard
    /// (.claude/rules/visibility.md, work/m5-replay-scrubber/plan.json, T10).
    /// </summary>
    [Test]
    public void Edit_SelectingAllAndDeletingBack_EmptiesTheFieldInTheTreeReadAfterIt()
    {
        using var run = new DrivenScreenRun();
        _ = Answer(run, ScreenControl.Type, $$"""{"widget":"{{CheckScreen.Field}}","text":"ale"}""");

        _ = Answer(run, ScreenControl.Edit, Editing(EditAction.SelectAll));
        var deleted = JsonDocument.Parse(Answer(run, ScreenControl.Edit, Editing(EditAction.DeleteBack)))
            .RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(deleted.GetProperty("widget").GetString(), Is.EqualTo(CheckScreen.Field));
            Assert.That(deleted.GetProperty("frame").GetInt64(), Is.GreaterThan(0), "the frame it fired at");
            Assert.That(
                WidgetNamed(Answer(run, ScreenControl.Tree), CheckScreen.Field).GetProperty("text").GetString(),
                Is.Empty);
        });
    }

    [Test]
    public void Edit_WhileNothingTakesTheKeyboard_SaysNoWidgetAnsweredAndLeavesTheRunAnswering()
    {
        using var run = new DrivenScreenRun();

        var edited = JsonDocument.Parse(Answer(run, ScreenControl.Edit, Editing(EditAction.DeleteBack)))
            .RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(edited.GetProperty("widget").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(edited.GetProperty("frame").GetInt64(), Is.GreaterThan(0), "it still reached a frame");
        });
    }

    [TestCase("not-an-id", "not an ID at all", TestName = "an edit named by a word with no pack in it")]
    [TestCase("economicon.ui:unsay-it", "no editing action of this engine", TestName = "an edit nothing has")]
    public void Edit_AnActionTheEngineDoesNotHave_SaysSoAndNamesTheOnesItDoes(string named, string says)
    {
        using var run = new DrivenScreenRun();

        var refused = Assert.Throws<InvalidOperationException>(
            () => Answer(run, ScreenControl.Edit, $$"""{"action":"{{named}}"}"""));

        Assert.That(refused!.Message, Does.Contain(named).And.Contains(says));
    }

    [Test]
    public void Scroll_ThePage_ShowsItsOffsetInTheTreeReadAfterIt()
    {
        using var run = new DrivenScreenRun();

        var turned = JsonDocument.Parse(
            Answer(run, ScreenControl.Scroll, $$"""{"widget":"{{CheckScreen.Page}}","notches":-1}""")).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(turned.GetProperty("refusal").GetString(), Is.EqualTo("none"));
            Assert.That(
                WidgetNamed(Answer(run, ScreenControl.Tree), CheckScreen.Page)
                    .GetProperty("state").GetProperty("scrollOffset").GetInt32(),
                Is.GreaterThan(0));
        });
    }

    [Test]
    public void Sort_TheTableByItsPriceColumn_ShowsTheNewOrderInTheTreeReadAfterIt()
    {
        using var run = new DrivenScreenRun();

        var sorted = JsonDocument.Parse(
            Answer(run, ScreenControl.Sort, $$"""{"widget":"{{CheckScreen.Table}}","column":1}""")).RootElement;

        var rows = WidgetNamed(Answer(run, ScreenControl.Tree), CheckScreen.Table).GetProperty("rows");
        Assert.Multiple(() =>
        {
            Assert.That(sorted.GetProperty("refusal").GetString(), Is.EqualTo("none"));
            Assert.That(
                WidgetNamed(Answer(run, ScreenControl.Tree), CheckScreen.Table)
                    .GetProperty("state").GetProperty("sortedColumn").GetInt32(),
                Is.EqualTo(1));

            // Smallest price first: iron at 10, then cloth at 30, of which the table shows two.
            Assert.That(
                rows.GetProperty("rows").EnumerateArray().Select(row => row.GetProperty("cells")[0].GetString()),
                Is.EqualTo(BySmallestPrice).AsCollection);
        });
    }

    /// <summary>
    /// A host serving control while no screen is open answers by name and at once. Without this the read
    /// would wait for a frame point that never comes and the client would be held for half a minute.
    /// </summary>
    [TestCase("ui:tree", "")]
    [TestCase("ui:click", """{"widget":"buy"}""")]
    [TestCase("ui:focus", """{"widget":"buy"}""")]
    public void AnyMethod_OnAHostWithNoScreenOpen_SaysSoRatherThanWaitingForAFrame(
        string name, string arguments)
    {
        var methods = ScreenControl.MethodsFor(
            static () => null,
            static () => 0,
            static () => throw new InvalidOperationException("no frame is drawn for a host with no screen"),
            static (_, _, _) => InputRefusal.None);

        var refused = Assert.Throws<InvalidOperationException>(() => Answered(methods, name, arguments));

        Assert.That(refused!.Message, Does.Contain("no screen open").And.Contains(name));
    }

    [TestCase("ui:tree", """{"frm":0}""", "frm", "'from'")]
    [TestCase("ui:click", """{"widget":"buy","notches":1}""", "notches", "'widget'")]
    [TestCase("ui:scroll", """{"widget":"buy","column":1}""", "column", "'notches'")]
    public void AnyMethod_GivenAnArgumentItDoesNotTake_SaysWhichItWasAndWhatItTakes(
        string name, string arguments, string unknown, string takes)
    {
        using var run = new DrivenScreenRun();

        var refused = Assert.Throws<InvalidOperationException>(() => Answer(run, name, arguments));

        Assert.That(refused!.Message, Does.Contain(unknown).And.Contains(takes).And.Contains(name));
    }

    [Test]
    public void NameOf_EveryRefusalAWidgetCanGive_IsItsOwnNameWithALoweredFirstLetter()
    {
        var named = Enum.GetValues<InputRefusal>().Select(ScreenControl.NameOf).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(named, Has.All.Match("^[a-z]"), "spelled as every other field of this API is");
            Assert.That(named, Is.Unique);
            Assert.That(named, Contains.Item("none").And.Contains("takesNoSort"));
        });
    }

    private static string Answer(DrivenScreenRun run, string name, string? arguments = null) =>
        Answered(run.Methods, name, arguments);

    // What a client asks ui:navigate for: the action's own ID, which is how a pack names the key it binds.
    private static string Acting(NavigationAction action) =>
        $$"""{"action":"{{NavigationActions.IdOf(action)}}"}""";

    // And what it asks ui:edit for, named the same way.
    private static string Editing(EditAction action) =>
        $$"""{"action":"{{EditActions.IdOf(action)}}"}""";

    private static int SelectedRow(DrivenScreenRun run) =>
        WidgetNamed(Answer(run, ScreenControl.Tree), CheckScreen.Table)
            .GetProperty("state").GetProperty("selectedRow").GetInt32();

    private static string Answered(
        IReadOnlyList<(string Name, ControlMethod Method)> methods, string name, string? arguments)
    {
        var method = methods
            .Single(method => string.Equals(method.Name, name, StringComparison.Ordinal)).Method;
        var request = new ControlRequest(
            name,
            default,
            string.IsNullOrEmpty(arguments) ? default : Encoding.UTF8.GetBytes(arguments));
        var written = new ArrayBufferWriter<byte>();
        using (var result = new Utf8JsonWriter(written))
        {
            method(request, result);
        }

        return Encoding.UTF8.GetString(written.WrittenSpan);
    }

    private static string TickAnswer(DrivenScreenRun run, string folder, string name) =>
        Answered(run.TickMethods(folder), name, null);

    private static string StateHash(DrivenScreenRun run, string folder) =>
        JsonDocument.Parse(TickAnswer(run, folder, "world:state-hash")).RootElement
            .GetProperty("stateHash").GetString()!;

    private static string Widget(string id) =>
        string.Create(CultureInfo.InvariantCulture, $$"""{"widget":"{{id}}"}""");

    private static JsonElement WidgetNamed(string tree, string id) =>
        JsonDocument.Parse(tree).RootElement.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal));
}
