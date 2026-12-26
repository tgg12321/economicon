// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Cli.Tests;
using Economicon.Core;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.WithoutSdl.Tests;

/// <summary>
/// What the screen of <c>econ serve</c> does on a machine that cannot render: it answers the tree and every
/// input by widget ID exactly as it does anywhere, because a screen is laid out and read and never drawn, and
/// only a picture is refused - in words, with an engine error (goal.md, <i>No graphics needed</i>). SDL is
/// unloadable here (<see cref="SdlMadeUnloadable"/>), which is the same machine a missing graphics driver
/// makes, and no GPU has to be broken to reach it.
/// </summary>
[NonParallelizable]
// An instance to each test: a serve given up on may still open its screen later, and must not hand it to the next.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class ServedScreenWithoutSdlTests : IDisposable
{
    // Design section 9: 0 ok, 3 an engine error.
    private const int Ok = 0;
    private const int EngineError = 3;
    private const string OneThread = "1";
    private const int SomePixels = 4;

    // The stand-in mod's dispatch desk, the world the served screen's bound button gives a command of.
    private const string DispatchWorld = """
        {
          "formatVersion": 2,
          "name": "test:dispatch-desk",
          "modules": [{ "id": "testmod:dispatch-desk", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    private static readonly NamespacedId Panel = new("test:panel");
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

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
    /// The whole of the goal's "no graphics needed": the same steps every host serving these methods is held
    /// to, answered by a serve on a machine that cannot make a GPU device, and then the one thing that does
    /// need one refused with an engine error and no picture written.
    /// </summary>
    [Test]
    public void TheScreen_WithSdlUnloadable_AnswersTheTreeAndEveryInputAndOnlyAPictureFails()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DispatchWorld));
        using var client = ControlCaller.ConnectTo(serving.Folder);
        var id = 1;

        ScreenMethodsByWidgetId.AnswerTheSameShapes(
            (method, arguments) => TheResultIn(client.Call(method, id++, arguments)),
            new ScreenMethodsByWidgetId.ScreenWidgets(
                WorkshopScreen.DispatchButton,
                WorkshopScreen.LockedButton,
                WorkshopScreen.Page,
                WorkshopScreen.Field,
                WorkshopScreen.Table));
        var refused = client.Call("world:screenshot", id, ThePictureOfThePanel());

        TestContext.Out.WriteLine(refused);
        Assert.Multiple(() =>
        {
            Assert.That(_screen!.CommandsGiven, Is.EqualTo(1), "the clicks that gave the bound command");
            Assert.That(refused, Does.Contain("cannot"), "a sentence saying the machine cannot render");
            Assert.That(serving.WaitForItToEnd(), Is.EqualTo(EngineError), serving.Problems);
            Assert.That(Directory.GetFiles(serving.Folder, "*.png"), Is.Empty, "pictures written");
        });
    }

    /// <summary>
    /// The mod's own widget kind answers on this machine too: its state fields are read and a click by ID
    /// moves them, with nothing of a renderer anywhere on the path (goal.md, <i>Mods</i>).
    /// </summary>
    [Test]
    public void AModsOwnWidget_WithSdlUnloadable_IsStillReadAndDrivenById()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DispatchWorld));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        var clicked = TheResultIn(client.Call("ui:click", 1, TheBar()));
        var warmth = TheWarmthIn(TheResultIn(client.Call("ui:tree", 2)));

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Does.Contain("\"refusal\":\"none\""), "the click on the mod's own widget");
            Assert.That(warmth, Is.GreaterThan(0), "the warmth the click left, as the mod's kind reports it");
            Assert.That(StopAndWaitFor(serving, client), Is.EqualTo(Ok), serving.Problems);
        });
    }

    private static string TheBar() => $$"""{"widget":"{{WorkshopScreen.Bar}}"}""";

    private static string ThePictureOfThePanel() => string.Format(
        CultureInfo.InvariantCulture,
        """{{"view":"{0}","width":{1},"height":{1}}}""",
        Panel,
        SomePixels);

    // Never drawn, because the host it would be opened on cannot be built here. It is a real registration all
    // the same: it is what makes the served world offer pictures at all.
    private static OpenViews APanelThatIsNeverDrawn() => (host, _) => host.OpenView(Panel, _ => { });

    private static string TheResultIn(string response)
    {
        using var answered = JsonDocument.Parse(response);
        return answered.RootElement.TryGetProperty("result", out var result)
            ? result.ToString()
            : throw new InvalidOperationException($"The serve refused the request: {response}");
    }

    private static long TheWarmthIn(string tree)
    {
        using var read = JsonDocument.Parse(tree);
        return read.RootElement.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(
                widget.GetProperty("id").GetString(), WorkshopScreen.Bar, StringComparison.Ordinal))
            .GetProperty("state").GetProperty("warmth").GetInt64();
    }

    private static int StopAndWaitFor(Serving serving, ControlClient client)
    {
        _ = client.Call("host:stop", int.MaxValue - 1);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        TheMod,
        (commands, _) => (_screen = new WorkshopScreen(commands)).ForAServe(),
        APanelThatIsNeverDrawn());

    private static ModuleCatalog TheMod => new(() => new DispatchModule());
}
