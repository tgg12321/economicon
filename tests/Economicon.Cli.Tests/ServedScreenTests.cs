// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The UI methods under <c>econ serve</c>: a world served with a screen handed in beside its modules answers
/// the tree as data and takes a click, a focus move, typed text, a scroll and a sort by widget ID, and a
/// click on a button bound to a command reaches the world. No graphics are needed for any of it - a serve has
/// no window and no frame loop, so the frames the screen is laid out and served at are the ones the requests
/// themselves ask for (work/m5-ui-control/goal.md, <i>Over the control API</i> and <i>No graphics needed</i>).
/// </summary>
// An instance to each test: a serve given up on may still open its screen later, and must not hand it to the next.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class ServedScreenTests : IDisposable
{
    // Design section 9: 0 the serve did what it was asked.
    private const int Ok = 0;

    // No scenario here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // Ticks enough that the turn the click's order was queued for has been played: a command submitted at
    // tick 0 lands a turn later, and a few ticks past that leave no doubt which tick applied it.
    private const int TicksTheOrderIsAppliedBy = 4;

    /// <summary>The mod's own widget kind, as the tree names it: a kind the engine registered none of.</summary>
    private const string WarmthBarKind = "testmod:warmth-bar";

    // The stand-in mod's dispatch desk: a table store of lanes, an action with a validation of its own and
    // the command type that runs it, all registered through the public module API as any mod's are.
    private const string DispatchWorld = """
        {
          "formatVersion": 2,
          "name": "test:dispatch-desk",
          "modules": [{ "id": "testmod:dispatch-desk", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private static readonly ScreenMethodsByWidgetId.ScreenWidgets TheWidgets = new(
        WorkshopScreen.DispatchButton,
        WorkshopScreen.LockedButton,
        WorkshopScreen.Page,
        WorkshopScreen.Field,
        WorkshopScreen.Table);

    private RunsFolder _runs = null!;
    private WorkshopScreen? _screen;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    public void Dispose()
    {
        _screen?.Dispose();
        _screen = null;
        _runs.Dispose();
    }

    /// <summary>
    /// The one set of steps every host serving these methods is held to, here against <c>econ serve</c>: the
    /// same steps run against a windowed host in <c>ScreenMethodsOverAHostTests</c>, and each asserts the
    /// shape of every answer, so an answer that differs between the two fails on the side that differs.
    /// </summary>
    [Test]
    public void TheUiMethods_FromAServeWithAScreenHandedIn_AnswerTheShapesEveryHostAnswers()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DispatchWorld));
        using var client = ControlCaller.ConnectTo(serving.Folder);
        var id = 1;

        ScreenMethodsByWidgetId.AnswerTheSameShapes(
            (method, arguments) => TheResultIn(client.Call(method, id++, arguments)),
            TheWidgets);

        Assert.That(StopAndWaitFor(serving, client, id), Is.EqualTo(Ok), serving.Problems);
    }

    /// <summary>
    /// What the goal is about end to end, and what CI runs on every system: a client reads the tree, clicks a
    /// button by ID, and the command that click gave shows in a state query after the tick that applied it.
    /// </summary>
    [Test]
    public void AClickOnABoundButton_ShowsInAStateQueryAfterTheTickThatAppliesIt()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DispatchWorld));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        var tree = JsonDocument.Parse(TheResultIn(client.Call("ui:tree"))).RootElement;
        var clicked = JsonDocument.Parse(
            TheResultIn(client.Call("ui:click", id: 2, TheWidget(WorkshopScreen.DispatchButton)))).RootElement;
        _ = client.Call("world:run-to", id: 3, TheTick(TicksTheOrderIsAppliedBy));
        var lane = JsonDocument.Parse(TheResultIn(client.Call("world:query", id: 4, TheLane()))).RootElement;

        TestContext.Out.WriteLine(lane.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(
                tree.GetProperty("widgets").EnumerateArray()
                    .Select(widget => widget.GetProperty("id").GetString()),
                Contains.Item(WorkshopScreen.DispatchButton),
                "the button in the tree the client read");
            Assert.That(clicked.GetProperty("refusal").GetString(), Is.EqualTo("none"), "the click");
            Assert.That(_screen!.CommandsGiven, Is.EqualTo(1), "the clicks that gave the bound command");
            Assert.That(
                lane.GetProperty("state").GetProperty("value").GetInt64(),
                Is.EqualTo(WorkshopScreen.Crates),
                "the crates the click's own order sent down the mod's lane");
            Assert.That(StopAndWaitFor(serving, client, 5), Is.EqualTo(Ok), serving.Problems);
        });
    }

    /// <summary>
    /// The mod's own widget kind, read and driven by ID over the control API: its state fields are the mod's
    /// own, the engine names none of them, and a click on it moves what they report (goal.md, <i>Mods</i>).
    /// </summary>
    [Test]
    public void AModsOwnWidget_IsReadAndDrivenByIdAndItsOwnStateFieldsShowTheChange()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DispatchWorld));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        var before = TheBarIn(client.Call("ui:tree"));
        var clicked = JsonDocument.Parse(
            TheResultIn(client.Call("ui:click", id: 2, TheWidget(WorkshopScreen.Bar)))).RootElement;
        var after = TheBarIn(client.Call("ui:tree", id: 3));

        TestContext.Out.WriteLine(after.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(before.GetProperty("kind").GetString(), Is.EqualTo(WarmthBarKind), "the mod's own kind");
            Assert.That(
                StateOf(before, "warmest").GetInt64(),
                Is.EqualTo(WorkshopScreen.Warmest),
                "the warmth the mod counts as full, which only the mod's kind reports");
            Assert.That(StateOf(before, "warmth").GetInt64(), Is.Zero, "the warmth before the click");
            Assert.That(clicked.GetProperty("refusal").GetString(), Is.EqualTo("none"), "the click on the bar");
            Assert.That(
                StateOf(after, "warmth").GetInt64(),
                Is.GreaterThan(0),
                "the warmth the click left, as the mod's own kind reports it");
            Assert.That(StopAndWaitFor(serving, client, 4), Is.EqualTo(Ok), serving.Problems);
        });
    }

    /// <summary>
    /// A serve handed no screen has no tree to answer from, so the UI methods are not in its table at all: a
    /// client is told the method is unknown rather than waiting on a screen no frame will ever serve.
    /// </summary>
    [Test]
    public void TheUiMethods_FromAServeHandedNoScreen_AreRefusedAsUnknown()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = Serving.Start(
            ["serve", scenarios.Write(DispatchWorld), "--runs", _runs.Path, "--threads", OneThread],
            _runs,
            new FakeClock(Now),
            TheMod);
        using var client = ControlCaller.ConnectTo(serving.Folder);

        var refused = JsonDocument.Parse(client.Call("ui:tree")).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(
                refused.GetProperty("error").GetProperty("message").GetString(),
                Does.Contain("ui:tree"));
            Assert.That(StopAndWaitFor(serving, client, 2), Is.EqualTo(Ok), serving.Problems);
        });
    }

    private static string TheWidget(string id) => $$"""{"widget":"{{id}}"}""";

    private static string TheTick(int tick) => string.Format(
        CultureInfo.InvariantCulture, """{{"tick":{0}}}""", tick);

    // The one cell of the mod's desk the bound button fills: its lane's crates, read as the one value a
    // query of that form answers.
    private static string TheLane() => string.Format(
        CultureInfo.InvariantCulture,
        """{{"query":"{0}/{1}/{2}"}}""",
        DispatchModule.Desk,
        WorkshopScreen.Lane,
        DispatchModule.CratesColumn);

    private static string TheResultIn(string response)
    {
        using var answered = JsonDocument.Parse(response);
        return answered.RootElement.TryGetProperty("result", out var result)
            ? result.ToString()
            : throw new InvalidOperationException($"The serve refused the request: {response}");
    }

    private static JsonElement TheBarIn(string response)
    {
        using var tree = JsonDocument.Parse(TheResultIn(response));
        return tree.RootElement.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(
                widget.GetProperty("id").GetString(), WorkshopScreen.Bar, StringComparison.Ordinal))
            .Clone();
    }

    private static JsonElement StateOf(JsonElement widget, string field) =>
        widget.GetProperty("state").GetProperty(field);

    private static int StopAndWaitFor(Serving serving, ControlClient client, int id)
    {
        _ = client.Call("host:stop", id);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        TheMod,
        (commands, _) => (_screen = new WorkshopScreen(commands)).ForAServe());

    private static ModuleCatalog TheMod => new(() => new DispatchModule());
}
