// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Cli.Tests;
using Economicon.Core;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.WithoutSdl.Tests;

/// <summary>
/// What <c>econ serve</c> does on a machine that cannot render: it serves and answers questions about the
/// world as usual, and a request for a picture is refused in words rather than crashing or leaving an empty
/// file behind (goal.md, T7). SDL is unloadable here (<see cref="SdlMadeUnloadable"/>), which is the same
/// machine a missing graphics driver makes, and no GPU has to be broken to reach it.
/// </summary>
[NonParallelizable]
public class ServedWithoutSdlTests
{
    // Design section 9: 0 ok, 3 an engine error.
    private const int Ok = 0;
    private const int EngineError = 3;
    private const string OneThread = "1";
    private const int SomePixels = 4;

    private const string FloorWorld = """
        {
          "formatVersion": 2,
          "name": "test:workshop-floor",
          "modules": [{ "id": "testmod:workshop-floor", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    private static readonly NamespacedId Panel = new("test:panel");
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // Serving and querying a world nobody asked for a picture of must need no graphics at all: a headless
    // server, a build machine or a container has no driver to load, and that is where most serves run
    // (T7, criterion 2). Without this the screenshot work could quietly make every serve pull in SDL.
    [Test]
    public void Serve_WithNoViews_RunsAndAnswersWithSdlUnloadable()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(FloorWorld));

        var answered = TheAnswerTo("call", "world:tick", "--runs", _runs.Path);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Does.Contain("tick"));
            Assert.That(StopAndWaitFor(serving), Is.EqualTo(Ok), serving.Problems);
        });
    }

    // A machine that cannot make a GPU device cannot make one later either, and SDL cannot be started twice
    // in one process, so the serve has nothing left to draw with: it tells the client why, in a sentence, and
    // ends with a failing exit code rather than answering every later picture the same way forever
    // (T7, criterion 4).
    [Test]
    public void Screenshot_OnAMachineThatCannotRender_RefusesAndEndsTheServeWithAnEngineError()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(FloorWorld), APanelThatIsNeverDrawn());

        var refused = TheRefusalOf(
            "call", "world:screenshot", "--view", Panel.ToString(), "--width", Pixels(SomePixels),
            "--height", Pixels(SomePixels), "--runs", _runs.Path);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("cannot"), "a sentence saying the machine cannot render");
            Assert.That(serving.WaitForItToEnd(), Is.EqualTo(EngineError), serving.Problems);
            Assert.That(Directory.GetFiles(serving.Folder, "*.png"), Is.Empty, "pictures written");
        });
    }

    // Never drawn, because the host it would be opened on cannot be built here. It is a real registration all
    // the same: it is what makes the served world offer pictures at all.
    private static OpenViews APanelThatIsNeverDrawn() => (host, _) => host.OpenView(Panel, _ => { });

    private static string Pixels(int side) => side.ToString(CultureInfo.InvariantCulture);

    private static string TheAnswerTo(params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(options, written, problems, new FakeClock(Now), TheMod);
        Assert.That(exitCode, Is.EqualTo(Ok), problems.ToString());
        return written.ToString();
    }

    // A refusal is an answer: the JSON goes to output and the sentence a shell shows to error (CallCommand).
    private static string TheRefusalOf(params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(options, written, problems, new FakeClock(Now), TheMod);
        Assert.That(exitCode, Is.EqualTo(EngineError), written.ToString());
        return problems.ToString();
    }

    private int StopAndWaitFor(Serving serving)
    {
        TheAnswerTo("call", "host:stop", "--runs", _runs.Path);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario, params OpenViews[] views) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        TheMod,
        views);

    private static ModuleCatalog TheMod => new(() => new FloorModule());
}
