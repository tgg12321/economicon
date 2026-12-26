// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.UI;
using NUnit.Framework;

namespace SampleScreen.Run.Tests;

/// <summary>
/// When an injected input reaches the sample's screen: a click on a button, a click on a table header, Tab,
/// an arrow key and typed text each show their effect in the first frame begun after the frame they were
/// applied at, which is the frame the answer itself names. Each holds with the simulation running and with it
/// held at a tick, and the held case shows the effect with no tick run for it.
/// </summary>
/// <remarks>
/// The frames are this fixture's own: it lays the screen out and serves the point where it stands still, as
/// the run's own loop does around <see cref="ServedScreen.Serve"/>, which is what lets a test say which frame
/// an effect landed in rather than only that it landed.
/// </remarks>
[TestFixture]
internal sealed class SampleScreenInputTests
{
    /// <summary>The size the screen is written at, which every supported size is a whole scale of.</summary>
    private const int Width = 1920;

    private const int Height = 1080;

    private const string StepButton = "samplescreen:step";

    private const string Table = "samplescreen:entries";

    private const string NoteField = "samplescreen:note";

    /// <summary>What a test types into the field, which is not what any frame put there.</summary>
    private const string Typed = "note";

    /// <summary>Which column a test sorts the table by: its readings, which are not its starting order.</summary>
    private const int ReadingColumn = 2;

    /// <summary>The frame an input is served at: the one the run is drawing, as the run numbers it.</summary>
    private const int TheFrameItIsAppliedAt = 0;

    /// <summary>
    /// The probe the acceptance asks for: an input served against the frame already in flight rather than
    /// the one it is applied at, which is one frame behind while every read stays truthful.
    /// </summary>
    private const int TheFrameAlreadyInFlight = -1;

    private OpenedScreen _screen = null!;
    private ServedScreen _served = null!;
    private long _frame;
    private int _numbersAnInput;
    private int _applied;
    private long _clicks;

    [SetUp]
    public void OpenTheScreen()
    {
        _clicks = 0;
        _frame = 0;
        _applied = 0;
        _numbersAnInput = TheFrameItIsAppliedAt;
        _screen = new OpenedScreen(() => _clicks++);
        _served = new ServedScreen(_screen.View);

        // One tick and one frame before any test, so the screen is showing published rows: a table with no
        // rows in it has no header to press and no row to move onto.
        DrawTheNextFrame(advancing: true);
    }

    [TearDown]
    public void CloseTheScreen()
    {
        _served.Dispose();
        _screen.Dispose();
    }

    [TestCase(true, TestName = "with the simulation running")]
    [TestCase(false, TestName = "with the simulation held at a tick")]
    public void Click_TheStepButton_ShowsItPressedInTheFirstFrameBegunAfterTheOneTheAnswerNames(bool advancing)
    {
        var input = WhatOneInputDid(
            _ => _served.ClickAndGiveWhatIsBound(StepButton, _served.AtMilliseconds), advancing);

        using var tree = input.Tree;
        Assert.Multiple(() =>
        {
            TheEffectLandedInTheFrameTheAnswerNames(input);
            Assert.That(
                TreeJson.Truth(TreeJson.WidgetNamed(tree, StepButton), "pressed"),
                Is.True,
                "the button the click landed on, as the tree of that frame says it");
            Assert.That(_clicks, Is.EqualTo(1), "the click gave the command the layout file bound to it");
        });
    }

    [TestCase(true, TestName = "with the simulation running")]
    [TestCase(false, TestName = "with the simulation held at a tick")]
    public void Click_ATableHeader_ShowsTheTableSortedByItInTheFirstFrameBegunAfterTheOneTheAnswerNames(
        bool advancing)
    {
        var started = RowNumbersOfTheTable();

        var input = WhatOneInputDid(
            screen => screen.SortBy(Table, ReadingColumn, _served.AtMilliseconds), advancing);

        using var tree = input.Tree;
        var table = TreeJson.WidgetNamed(tree, Table);
        Assert.Multiple(() =>
        {
            TheEffectLandedInTheFrameTheAnswerNames(input);
            Assert.That(TreeJson.State(table, "sortedColumn"), Is.EqualTo(ReadingColumn));
            Assert.That(
                TreeJson.RowNumbers(table),
                Is.Not.EqualTo(started),
                "the rows the table shows, in the order the press put them in");
        });
    }

    [TestCase(true, TestName = "with the simulation running")]
    [TestCase(false, TestName = "with the simulation held at a tick")]
    public void Navigate_ToTheNextWidget_GivesItTheKeyboardInTheFirstFrameBegunAfterTheOneTheAnswerNames(
        bool advancing)
    {
        string? answeredBy = null;
        var input = WhatOneInputDid(
            screen =>
            {
                var answered = screen.Navigate(NavigationAction.FocusTheNext);
                answeredBy = answered == WidgetTree.NoWidget ? null : screen.IdOf(answered);
                return answered == WidgetTree.NoWidget ? InputRefusal.TakesNoFocus : InputRefusal.None;
            },
            advancing);

        using var tree = input.Tree;
        Assert.Multiple(() =>
        {
            TheEffectLandedInTheFrameTheAnswerNames(input);
            Assert.That(
                answeredBy, Is.EqualTo(StepButton), "the first widget of the screen that takes the keyboard");
            Assert.That(TreeJson.Focused(TreeJson.WidgetNamed(tree, StepButton)), Is.True);
        });
    }

    [TestCase(true, TestName = "with the simulation running")]
    [TestCase(false, TestName = "with the simulation held at a tick")]
    public void Navigate_DownInsideTheFocusedTable_MovesItsRowInTheFirstFrameBegunAfterTheOneTheAnswerNames(
        bool advancing)
    {
        Assert.That(_screen.View.Tree.Focus(Table), Is.EqualTo(InputRefusal.None));
        DrawTheNextFrame(advancing);
        var before = SelectedRowOfTheTable();

        var input = WhatOneInputDid(
            screen => screen.Navigate(NavigationAction.MoveDown) == WidgetTree.NoWidget
                ? InputRefusal.TakesNoFocus
                : InputRefusal.None,
            advancing);

        using var tree = input.Tree;
        Assert.Multiple(() =>
        {
            TheEffectLandedInTheFrameTheAnswerNames(input);
            Assert.That(
                TreeJson.State(TreeJson.WidgetNamed(tree, Table), "selectedRow"),
                Is.EqualTo(before + 1),
                "one row down inside the widget holding the keyboard");
        });
    }

    [TestCase(true, TestName = "with the simulation running")]
    [TestCase(false, TestName = "with the simulation held at a tick")]
    public void Type_IntoTheField_ShowsTheTextInTheFirstFrameBegunAfterTheOneTheAnswerNames(bool advancing)
    {
        var input = WhatOneInputDid(screen => screen.TypeInto(NoteField, Typed), advancing);

        using var tree = input.Tree;
        Assert.Multiple(() =>
        {
            TheEffectLandedInTheFrameTheAnswerNames(input);
            Assert.That(TreeJson.Text(TreeJson.WidgetNamed(tree, NoteField)), Is.EqualTo(Typed));
            Assert.That(
                TreeJson.State(TreeJson.WidgetNamed(tree, NoteField), "caret"),
                Is.EqualTo(Typed.Length),
                "after what was typed");
        });
    }

    /// <summary>
    /// The probe every one of the tests above is held against: a serve that answers an input against the
    /// frame already in flight, while answering a read of the tree with the frame it was really taken at, is
    /// one frame out. The effect then lands two frames past the one the answer names, which is the one line
    /// every test above shares, so none of them can pass over it.
    /// </summary>
    [Test]
    public void Click_AnsweredAgainstTheFrameAlreadyInFlight_NamesAFrameTooEarlyForTheEffectItShows()
    {
        _numbersAnInput = TheFrameAlreadyInFlight;

        var input = WhatOneInputDid(
            _ => _served.ClickAndGiveWhatIsBound(StepButton, _served.AtMilliseconds),
            advancing: true);

        using var tree = input.Tree;
        Assert.Multiple(() =>
        {
            Assert.That(
                TreeJson.Truth(TreeJson.WidgetNamed(tree, StepButton), "pressed"),
                Is.True,
                "the click still landed; what the probe gets wrong is the frame it is answered against");
            Assert.That(
                input.FrameOfTheTree,
                Is.EqualTo(input.AppliedAt + 2),
                "two frames past the one the answer names, so that frame is not the one before the effect");
        });
    }

    // Every input test's own check: the answer names the frame the input was applied at, the frame after it is
    // the one whose tree carries the effect, and a run held at a tick ran none for it. The probe above is
    // what gives the middle line its content.
    private static void TheEffectLandedInTheFrameTheAnswerNames(DrivenOnce input)
    {
        Assert.That(input.Refusal, Is.EqualTo(InputRefusal.None), "the input reached the widget");
        Assert.That(input.AppliedAt, Is.GreaterThan(0), "the frame the input was applied at");
        Assert.That(
            input.FrameOfTheTree,
            Is.EqualTo(input.AppliedAt + 1),
            "the first frame begun after the one the answer names");
        Assert.That(
            input.TickAfterwards,
            input.Advancing ? Is.GreaterThan(input.TickBefore) : Is.EqualTo(input.TickBefore),
            input.Advancing
                ? "the simulation really was running while the input was driven"
                : "a run held at a tick shows the effect without running one");
    }

    // One input driven the way a client drives it: lodged from a thread of its own, applied by the frame that
    // serves it, and read back off the first frame begun after that one. The frames are drawn here, so the
    // numbers below are this fixture's own and not a host's.
    private DrivenOnce WhatOneInputDid(DrivenInput input, bool advancing)
    {
        var before = _screen.World.Tick;
        var answer = default(InputAnswer);
        Exception? threw = null;
        var agent = new Thread(() =>
        {
            // Caught and thrown again on the test's own thread: an exception left on a thread of its own
            // ends the whole process, which would read as a crashed run rather than a failing test.
            try
            {
                answer = _served.Reads.Drive(input);
            }
            catch (Exception problem) when (problem is InvalidOperationException or TimeoutException)
            {
                threw = problem;
            }
        })
        {
            IsBackground = true,
            Name = "sample screen input",
        };
        agent.Start();
        DrawFramesUntilTheInputIsApplied(advancing, agent);
        agent.Join();
        if (threw is { } refused)
        {
            Assert.Fail($"The screen refused the input on its own thread: {refused}");
        }

        DrawTheNextFrame(advancing);
        return new DrivenOnce(
            answer.Refusal,
            answer.Frame,
            _frame,
            before,
            _screen.World.Tick,
            advancing,
            TreeJson.Of(_screen.View.Tree, _frame));
    }

    // Draws frames until the frame thread has applied what the agent lodged. A frame drawn before the agent
    // reached the gate serves nothing and costs one frame; which frame did apply it is what the answer says.
    // The loop stops at an agent that has left without lodging anything, so a refusal on its own thread fails
    // the test rather than drawing for ever.
    private void DrawFramesUntilTheInputIsApplied(bool advancing, Thread agent)
    {
        _applied++;
        while (_served.Reads.InputsApplied < _applied && agent.IsAlive)
        {
            DrawTheNextFrame(advancing, _numbersAnInput);
        }
    }

    // One frame of the run: the tick's publications where the simulation is running, the layout, and then the
    // point where the screen stands still. Exactly the order the program's own loop keeps.
    private void DrawTheNextFrame(bool advancing, int numberedBy = TheFrameItIsAppliedAt)
    {
        if (advancing)
        {
            ScreenFrames.TakeTheNextTickOf(_screen.World, _screen.View);
        }

        _frame++;
        _screen.View.Draw(Width, Height, TreeJson.ADrawList());
        _served.Serve(_frame + numberedBy);
    }

    private int[] RowNumbersOfTheTable()
    {
        using var tree = TreeJson.Of(_screen.View.Tree, _frame);
        return TreeJson.RowNumbers(TreeJson.WidgetNamed(tree, Table));
    }

    private int SelectedRowOfTheTable()
    {
        using var tree = TreeJson.Of(_screen.View.Tree, _frame);
        return TreeJson.State(TreeJson.WidgetNamed(tree, Table), "selectedRow");
    }

    /// <summary>
    /// What one driven input left behind: what the screen made of it, the frame its answer names, the frame
    /// the tree beside it was laid out at, the tick either side of it, whether the simulation was running,
    /// and that tree.
    /// </summary>
    private sealed record DrivenOnce(
        InputRefusal Refusal,
        long AppliedAt,
        long FrameOfTheTree,
        long TickBefore,
        long TickAfterwards,
        bool Advancing,
        JsonDocument Tree);
}
