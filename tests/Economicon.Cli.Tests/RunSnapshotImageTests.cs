// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The path the bytes, images, reports and commands work share end to end: a scenario of a mod's own, whose
/// scripted orders carry byte payloads the mod's validation accepts and refuses, run with
/// <c>econ run --snapshot</c>, reported on, and then drawn as a picture of the mod's grid store with
/// <c>econ inspect --image</c>. No single child's test crosses all four: this one does.
/// </summary>
[TestFixture]
internal sealed class RunSnapshotImageTests
{
    private const int Ok = 0;
    private const string OneThread = "1";
    private const int TicksTheScenarioRuns = 4;
    private const string LaneFull = "testmod:lane-full";

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    [SetUp]
    public void SetUp()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void TearDown()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    [Test]
    public void RunOfAModsScenarioWithOrders_ThenInspectOfItsSnapshot_DrawsTheModsGridAsItStoodAtTheLastTick()
    {
        var run = TheRun(out var error);
        Assert.That(run, Is.EqualTo(Ok), error);
        using var pictures = SnapshotFolder.Create();
        var picture = pictures.PathOfOneToBeWritten("floor.png");

        var drawn = TheInspection([TheSnapshot(), FloorModule.Floor.ToString(), "--image", picture], out var drawingError);

        Assert.That(drawn, Is.EqualTo(Ok), drawingError);
        var png = PngFile.Read(File.ReadAllBytes(picture));
        Assert.Multiple(() =>
        {
            Assert.That(png.Width, Is.EqualTo(FloorModule.Width));
            Assert.That(png.Height, Is.EqualTo(FloorModule.Height));
            Assert.That(png.Pixels, Is.EqualTo(PixelsOf(FloorModule.WarmthAfter(TicksTheScenarioRuns))));
        });
    }

    [Test]
    public void RunOfAModsScenarioWithOrders_CountsTheOneItsModApplied_AndNamesTheOneTheModRefused()
    {
        var run = TheRun(out var error);

        Assert.That(run, Is.EqualTo(Ok), error);
        var report = TheReport();
        var orders = report.GetProperty("commands");
        Assert.Multiple(() =>
        {
            Assert.That(orders.GetProperty("submitted").GetInt64(), Is.EqualTo(2));
            Assert.That(orders.GetProperty("applied").GetInt64(), Is.EqualTo(1));
            Assert.That(orders.GetProperty("rejected").GetInt64(), Is.EqualTo(1));
        });
        var refused = report.GetProperty("rejectedCommands");
        Assert.That(refused.GetArrayLength(), Is.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(refused[0].GetProperty("slot").GetInt32(), Is.EqualTo(1));
            Assert.That(refused[0].GetProperty("type").GetString(), Is.EqualTo(DispatchModule.Dispatch.ToString()));
            Assert.That(refused[0].GetProperty("reason").GetString(), Is.EqualTo(LaneFull));
        });
    }

    // The mod's dispatch desk and its workshop floor in one scenario: the desk takes the scripted orders (the
    // second one asks for more crates than a lane holds, so the mod refuses it), the floor gives the run a
    // grid store a picture can be drawn from.
    private string TheScenario() => _scenarios.Write(
        $$"""
        {
          "formatVersion": 2,
          "name": "testmod:dispatch-desk-floor",
          "modules": [
            { "id": "testmod:dispatch-desk", "version": "1.0.0" },
            { "id": "testmod:workshop-floor", "version": "1.0.0" }
          ],
          "seed": 7,
          "ticks": {{TicksTheScenarioRuns}},
          "slots": 2,
          "settings": { "checkpointInterval": 1, "pageSize": 10 },
          "commands": [
            { "slot": 0, "afterTick": 0, "type": "testmod:dispatch", "payload": "010000000400000000000000" },
            { "slot": 1, "afterTick": 1, "type": "testmod:dispatch", "payload": "010000000700000000000000" }
          ],
          "assertions": [
            { "select": "testmod:desk/1/0", "expected": 4, "tick": 1 },
            { "select": "testmod:desk/1/0", "expected": 4, "tick": 3 }
          ]
        }
        """);

    private static ModuleCatalog TheMod =>
        new(() => new DispatchModule(), () => new FloorModule());

    private int TheRun(out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["run", TheScenario(), "--runs", _runs.Path, "--threads", OneThread, "--snapshot"],
            written,
            problems,
            new FakeClock(Now),
            TheMod);
        error = problems.ToString();
        return code;
    }

    private static int TheInspection(string[] asked, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(["inspect", .. asked], written, problems, TimeProvider.System, TheMod);
        error = problems.ToString();
        return code;
    }

    private string TheSnapshot() => Path.Combine(_runs.Runs()[0], "world.snapshot");

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;

    private static byte[] PixelsOf(long[] cells)
    {
        var pixels = new byte[cells.Length * 3];
        var coldest = cells.Min();
        var warmest = cells.Max();
        for (var cell = 0; cell < cells.Length; cell++)
        {
            var colour = FieldRamp.ColourOf(cells[cell], coldest, warmest);
            pixels[cell * 3] = colour.Red;
            pixels[(cell * 3) + 1] = colour.Green;
            pixels[(cell * 3) + 2] = colour.Blue;
        }

        return pixels;
    }
}
