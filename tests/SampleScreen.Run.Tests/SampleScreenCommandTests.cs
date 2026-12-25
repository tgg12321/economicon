// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace SampleScreen.Run.Tests;

/// <summary>
/// What the sample's toolbar does: the button the layout file bound to the module's own command gives that
/// command, the button the file turned off takes no click, the note about the first button opens while the
/// pointer rests on it, and the field takes typed text. The effect of a command is read back through a state
/// query over the running world, which is the same query <c>econ inspect</c> and the control API answer.
/// </summary>
[TestFixture]
internal sealed class SampleScreenCommandTests
{
    /// <summary>The size the screen is written at, which every supported size is a whole scale of.</summary>
    private const int Width = 1920;

    private const int Height = 1080;

    /// <summary>The player slot a click's order comes from: this world has one.</summary>
    private const int TheOnlySlot = 0;

    /// <summary>How far the pointer has to rest before the note opens, past the engine's own delay.</summary>
    private const long RestedLongEnough = 10_000;

    /// <summary>The query text an agent types to read how far the lines have been stepped on.</summary>
    private const string StepsQuery = "samplescreen:steps/0/0";

    private const string StepButton = "samplescreen:step";

    private const string HeldButton = "samplescreen:hold";

    private const string StepNote = "samplescreen:step-note";

    private const string NoteField = "samplescreen:note";

    private PackSet _packs = null!;
    private FontLibrary _fonts = null!;
    private JsonLinesLog _log = null!;
    private MetricSampler _metrics = null!;
    private JobScheduler _jobs = null!;
    private ScreenLibrary _screens = null!;
    private int _font;
    private World _world = null!;
    private ScreenView _view = null!;
    private long _ordered;

    [SetUp]
    public void OpenTheScreen()
    {
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _metrics = new MetricSampler(8);
        _jobs = new JobScheduler(1);
        _packs = SampleScreenRun.OpenPacks(SampleScreenRun.BesideTheProgram);
        _screens = SampleScreenRun.TheScreensOf(_packs);
        _fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, _log.CreateLogger("engine:text"));
        _font = SampleScreenRun.TheFontOf(_packs, _fonts);
        _ordered = 0;
        _view = AScreen(OrderOneStep);
        _world = AWorld();
        _view.Subscribe(_world);
        DrawTheNextTick();
    }

    [TearDown]
    public void CloseTheScreen()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _packs.Dispose();
        _log.Dispose();
    }

    /// <summary>
    /// The whole path a click takes: the widget ID names the button, the button gives the view model's bound
    /// command, the command reaches the world as an order, and the tick that applies it leaves the effect
    /// where a state query reads it.
    /// </summary>
    [Test]
    public void Click_TheStepButtonById_ShowsTheOrderInAStateQueryAfterTheTickThatAppliesIt()
    {
        Assert.That(StepsRead(), Is.Zero, "nothing has been ordered yet");

        Assert.That(_view.Click(StepButton, RestedLongEnough), Is.EqualTo(InputRefusal.None));
        DrawTheNextTick();

        Assert.That(StepsRead(), Is.EqualTo(1));
    }

    /// <summary>
    /// And the readings on the screen moved with it: one step carries every line a tick's worth further
    /// along, so the stepped screen reads what an unstepped one reads a tick later and not what that one
    /// reads at the same tick.
    /// </summary>
    [Test]
    public void Click_TheStepButtonById_ShowsEveryLineATicksWorthFurtherAlongInTheNextTree()
    {
        var (atTheSameTick, aTickLater) = AnUnsteppedScreensRows();

        Assert.That(_view.Click(StepButton, RestedLongEnough), Is.EqualTo(InputRefusal.None));
        DrawTheNextTick();

        using var tree = TreeJson.Of(_view.Tree);
        var stepped = TreeJson.Rows(TreeJson.WidgetNamed(tree, "samplescreen:lines"));
        Assert.Multiple(() =>
        {
            Assert.That(stepped, Is.EqualTo(aTickLater), "a step is a tick's worth of movement");
            Assert.That(stepped, Is.Not.EqualTo(atTheSameTick), "and the tick alone is not it");
        });
    }

    [Test]
    public void Click_TheButtonTheLayoutFileTurnedOffById_IsRefusedAsDisabledAndOrdersNothing()
    {
        var refusal = _view.Click(HeldButton, RestedLongEnough);
        DrawTheNextTick();

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.Disabled));
            Assert.That(_ordered, Is.Zero, "a refused click gives no command");
            Assert.That(StepsRead(), Is.Zero);
        });
    }

    /// <summary>
    /// A command's payload was written by a player, a peer or a save, so the action checks it rather than
    /// taking it as given: an order of a step backwards or of more than the whole cycle at once is refused,
    /// and nothing of the world moves. An order of nothing is refused too and is not a case here: taking one
    /// would step the lines on by nothing, which no test could tell from refusing it.
    /// </summary>
    [TestCase(-1L, TestName = "an order of a step backwards")]
    [TestCase(SampleScreenModule.MostStepsAtOnce + 1, TestName = "an order of more than the whole cycle")]
    public void Advance_ACommandOrderingStepsTheActionRefuses_LeavesTheStepsWhereTheyWere(long steps)
    {
        Order(steps);
        DrawTheNextTick();

        Assert.That(StepsRead(), Is.Zero);
    }

    [Test]
    public void Advance_ACommandOrderingTheMostStepsTheActionTakes_IsTakenAndStepsThemAll()
    {
        Order(SampleScreenModule.MostStepsAtOnce - 1);
        DrawTheNextTick();

        Assert.That(StepsRead(), Is.EqualTo(SampleScreenModule.MostStepsAtOnce - 1));
    }

    [Test]
    public void Tree_TheButtonTheLayoutFileTurnedOff_ReadsAsDisabledAndTheOtherDoesNot()
    {
        using var tree = TreeJson.Of(_view.Tree);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.Disabled(TreeJson.WidgetNamed(tree, HeldButton)), Is.True);
            Assert.That(TreeJson.Disabled(TreeJson.WidgetNamed(tree, StepButton)), Is.False);
            Assert.That(
                TreeJson.StateText(TreeJson.WidgetNamed(tree, StepButton), "command"),
                Is.EqualTo("Step"),
                "the command the layout file bound to it, as the tree says it");
        });
    }

    [Test]
    public void Tree_WhileThePointerRestsOnTheButtonTheNoteIsAbout_HoldsTheNoteWithItsText()
    {
        RestThePointerOnTheStepButton();

        using var tree = TreeJson.Of(_view.Tree);
        var note = TreeJson.WidgetNamed(tree, StepNote);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.Kind(note), Is.EqualTo("engine:tooltip"));
            Assert.That(TreeJson.Shown(note), Is.True);
            Assert.That(TreeJson.Text(note), Is.EqualTo("Orders every line one step on"));
        });
    }

    [Test]
    public void Tree_OnceThePointerHasLeftThatButton_HoldsTheNoteNoLonger()
    {
        RestThePointerOnTheStepButton();

        _view.Tree.ReportThePointerLeft();
        _view.Draw(Width, Height, TreeJson.ADrawList());

        using var tree = TreeJson.Of(_view.Tree);
        Assert.That(TreeJson.Shown(TreeJson.WidgetNamed(tree, StepNote)), Is.False);
    }

    [Test]
    public void TypeInto_TheTextFieldById_ShowsItsTextItsCaretAndItsSelectionInTheNextTree()
    {
        Assert.That(_view.Tree.TypeInto(NoteField, "note"), Is.EqualTo(InputRefusal.None));
        _view.Draw(Width, Height, TreeJson.ADrawList());

        using var tree = TreeJson.Of(_view.Tree);
        var field = TreeJson.WidgetNamed(tree, NoteField);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.Kind(field), Is.EqualTo("engine:text-field"));
            Assert.That(TreeJson.Text(field), Is.EqualTo("note"));
            Assert.That(TreeJson.State(field, "caret"), Is.EqualTo("note".Length), "after what was typed");
            Assert.That(TreeJson.State(field, "selectionFrom"), Is.EqualTo("note".Length));
            Assert.That(TreeJson.State(field, "selectionTo"), Is.EqualTo("note".Length), "nothing selected");
        });
    }

    // What a click on the step button orders, as the program wires it: one step, submitted into the world
    // the screen is reading, for the tick the world runs next. A run's own click goes through the host's map
    // of actions to commands and its session; here the one slot submits straight to the world, so what is
    // being read is the module's command and the screen's binding to it and no host in between.
    private void OrderOneStep() => Order(1);

    private void Order(long steps)
    {
        _ordered++;
        _world.Submit(
            SampleScreenModule.StepCommand,
            TheOnlySlot,
            _world.Tick,
            _ordered,
            steps,
            static (ByteWriter payload, in long ordered) => payload.WriteInt64(ordered));
    }

    // How far the lines have been stepped on, read by the query text an agent types, answered off the running
    // world by the same reader econ inspect and the control API answer with.
    private long StepsRead()
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(StepsQuery, out var query), Is.Null);
        using var answer = new MemoryStream();
        WorldStateJson.Write(_world, query, StateLimits.Of(8, 64).FirstPage, answer);
        answer.Position = 0;
        using var read = System.Text.Json.JsonDocument.Parse(answer);
        return read.RootElement.GetProperty("value").GetInt64();
    }

    // What a screen over an unstepped world of the same module shows at the tick this fixture's screen is
    // about to draw, and at the tick after it. A world of its own and not this one: the two are the same
    // simulation apart from the step, so the pair says what the step itself did and what the tick alone did.
    private (string[] AtTheSameTick, string[] ATickLater) AnUnsteppedScreensRows()
    {
        // A sampler and a job scheduler of its own: a world registers the engine's own metrics on the sampler
        // it is built with, and one sampler holds one series per metric.
        using var jobs = new JobScheduler(1);
        using var metrics = new MetricSampler(8);
        var view = AScreen(() => Assert.Fail("The unstepped screen ordered a step."));
        var world = AWorld(jobs, metrics);
        view.Subscribe(world);
        DrawTheNextTickOf(world, view);
        DrawTheNextTickOf(world, view);
        var atTheSameTick = RowsOf(view);
        DrawTheNextTickOf(world, view);
        return (atTheSameTick, RowsOf(view));
    }

    private static string[] RowsOf(ScreenView view)
    {
        using var tree = TreeJson.Of(view.Tree);
        return TreeJson.Rows(TreeJson.WidgetNamed(tree, "samplescreen:lines"));
    }

    // A second screen over the same loaded packs, which a test uses to compare one run against another.
    private ScreenView AScreen(Action stepTheLines) =>
        new(_screens,
            new NamespacedId(SampleScreenArguments.DefaultScreen),
            SampleScreenRun.TheFaceOf(_fonts, _font),
            SampleScreenRun.PixelSize,
            SampleScreenModule.DefaultLines,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            stepTheLines);

    private World AWorld(JobScheduler? jobs = null, MetricSampler? metrics = null) =>
        new WorldBuilder([new SampleScreenModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = metrics ?? _metrics,
            Profiler = new Profiler(TimeProvider.System, 8),
            Jobs = jobs ?? _jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleScreenModule.DefaultLines,
            TimedTickCapacity = 1,
        }.Build();

    // Two pointer frames over the middle of the step button, the second long enough after the first that the
    // note's delay has passed: a tooltip's clock is the frames reported to the screen and nothing else.
    private void RestThePointerOnTheStepButton()
    {
        var box = _view.Tree.PixelRectangleOf(_view.Tree.WidgetOf(StepButton));
        var x = box.X + (box.Width / 2);
        var y = box.Y + (box.Height / 2);
        _view.Tree.ReportPointer(new PointerFrame(x, y) { AtMilliseconds = 0 });
        _view.Tree.ReportPointer(new PointerFrame(x, y) { AtMilliseconds = RestedLongEnough });
        _view.Draw(Width, Height, TreeJson.ADrawList());
    }

    // One tick of the sample's world and the one frame that draws what it published, as a run does.
    private void DrawTheNextTick() => DrawTheNextTickOf(_world, _view);

    private static void DrawTheNextTickOf(World world, ScreenView view)
    {
        world.Advance();
        Assert.That(view.Handover.TryTake(out var published), Is.True, "the tick published nothing");
        try
        {
            view.Show(published.Tick, published.Rows);
        }
        finally
        {
            view.Handover.Release();
        }

        view.Draw(Width, Height, TreeJson.ADrawList());
    }
}
