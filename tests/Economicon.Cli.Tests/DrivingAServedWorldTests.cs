// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The whole control API as an agent uses it (goal.md, "Claude at the controls"): one served world, driven
/// from start to stop through <c>econ call</c> alone, with every step asserting its own answer. Each step is
/// covered on its own elsewhere; this is the one test that proves they work together over a single serve, in
/// the order an agent sends them, and that nothing a later step does undoes an earlier one.
/// </summary>
public class DrivingAServedWorldTests
{
    private const int Ok = 0;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // The tick a world under econ serve sits at before a step or a run-to request reaches it.
    private const int Paused = 0;

    // The tick the one step of the drive reaches, which is the tick the orders sent before it land in.
    private const int AfterOneStep = 1;

    // How far the drive runs the world on, as the goal names it.
    private const int TheTickRunTo = 100;

    // The stand-in mod's state the drive reads: the stockroom's shelves, the floor's warmth and the desk the
    // client's own orders land on.
    private const string TheStock = "testmod:stock";
    private const int Shelves = 4;
    private const int ShelvesInASmallPage = 2;
    private const string TheDesk = "testmod:desk";

    // The first order the mod's bench placed, which is still on the bench one tick in, and the field of it a
    // watch is set on: the widgets it asks for.
    private const string TheFirstOrder = "0#1";
    private const string TheFirstOrdersWidgets = "testmod:order/0#1/0";

    // The tick that order comes off the bench, which is the next change the watch on it sees, and what the
    // engine's own step that applies a removal is called. Coming off the bench is the only change that
    // happens to it: an order's widgets stand until it is taken off, so the watch logs one change and stops.
    private const int TheTickTheOrderIsTakenOff = OrdersModule.TicksAnOrderTakes;
    private const int ChangesTheWatchSees = 1;
    private const int TheFirstChangeTheWatchSees = 0;
    private const string TheStepThatRemovesIt = "engine:apply-structural-changes";
    private const string TheModuleThatOwnsEntities = "engine:entities";

    // A lane of the mod's desk its own system does not fill, so crates there came from the client's order
    // and nothing else, and how many that order sends.
    private const string TheModsTunable = "testmod:crates-a-tick";
    private const string TheModsCommand = "testmod:dispatch";
    private const int ALaneTheModLeavesAlone = 1;
    private const long CratesTheOrderSends = 4;

    // A world that checks its rules every tick is a world that checks store access, which is what a watch
    // needs (Economicon.Sim, World.Watch): the drive is a debug run, as the goal asks.
    private const int CheckedEveryTick = 1;

    private const int BytesAPixelRead = 4;
    private const byte Opaque = 255;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 22, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // Fourteen calls over one live serve, each a pipe round trip: 0.5 s on an idle PC, but over the fast
    // tier's 3 s cap when the gate runs the suites side by side on a loaded one (seen twice, 3.1 s and 3.2 s).
    // It runs in the full gate and on CI at every push instead; trimming steps would cost the very coverage
    // this test exists for.
    [Test]
    [Category("Slow")]
    public void AWorldDrivenThroughCallAlone_AnswersEachStepOfTheDrive()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var paused = TheBinary(TheCallOf("world:tick"), out var sittingAt, out var unread);
        var set = TheBinary(TheSetOfTheModsTunable, out var where, out var refusedTheSet);
        var submitted = TheBinary(TheSubmitOfTheModsCommand, out var landed, out var refusedTheOrder);
        var stepped = TheBinary(TheCallOf("world:step"), out var afterAStep, out var notStepped);
        var desk = TheBinary(TheQueryOf(TheDesk), out var lanes, out var deskUnread);
        var entity = TheBinary(TheQueryOf(TheFirstOrder), out var order, out var orderUnread);
        var watch = TheBinary(TheWatchOfTheFirstOrdersWidgets, out var watching, out var notWatched);
        var ran = TheBinary(TheRunTo(TheTickRunTo), out var afterTheRun, out var notRun);
        var watched = TheBinary(TheCallOf("world:watched"), out var changes, out var changesUnread);
        var stock = TheBinary(TheQueryOf(TheStock), out var shelves, out var stockUnread);
        var smallPage = TheBinary(ThePageOf(TheStock, ShelvesInASmallPage), out var firstTwo, out var pageUnread);
        var drawn = TheBinary(TheFieldImageOfTheFloor, out var picture, out var notDrawn);
        var snapshot = TheBinary(TheCallOf("world:snapshot"), out var taken, out var notTaken);
        var snapshotPath = TheResultIn(taken).GetProperty("path").GetString()!;
        var inspected = TheBinary([.. TheInspectOf(snapshotPath, TheStock)], out var saved, out var unreadable);
        var exitCode = StopAndWaitFor(serving);

        var image = TheResultIn(picture);
        var warmth = FloorModule.WarmthAfter(TheTickRunTo);
        var floor = new PngDecoder().Read(
            File.ReadAllBytes(image.GetProperty("path").GetString()!), image.GetProperty("path").GetString()!);
        Assert.Multiple(() =>
        {
            Assert.That(paused, Is.EqualTo(Ok), unread);
            Assert.That(TheTickIn(sittingAt), Is.EqualTo(Paused), "a serve starts paused");

            Assert.That(set, Is.EqualTo(Ok), refusedTheSet);
            Assert.That(TheResultIn(where).GetProperty("queuedForTick").GetInt64(), Is.EqualTo(Paused));
            Assert.That(submitted, Is.EqualTo(Ok), refusedTheOrder);
            Assert.That(TheResultIn(landed).GetProperty("queuedForTick").GetInt64(), Is.EqualTo(Paused));
            Assert.That(stepped, Is.EqualTo(Ok), notStepped);
            Assert.That(TheTickIn(afterAStep), Is.EqualTo(AfterOneStep), "the one tick the step ran");

            // Both orders took effect in the tick the step ran: the tunable is what the mod's own system
            // dispatched into its lane, and the command is the crates nothing but the client sent.
            Assert.That(desk, Is.EqualTo(Ok), deskUnread);
            Assert.That(
                TheLaneIn(lanes, DispatchModule.LaneTheModFills),
                Is.EqualTo(DispatchModule.MostCratesATick),
                "the tunable the client set");
            Assert.That(
                TheLaneIn(lanes, ALaneTheModLeavesAlone),
                Is.EqualTo(CratesTheOrderSends),
                "the command the client submitted");

            Assert.That(entity, Is.EqualTo(Ok), orderUnread);
            Assert.That(TheStateIn(order).GetProperty("shape").GetString(), Is.EqualTo("entity"));
            Assert.That(TheStateIn(order).GetProperty("entity").GetString(), Is.EqualTo(TheFirstOrder));
            Assert.That(TheStateIn(order).GetProperty("components").GetArrayLength(), Is.GreaterThan(0));

            // A watch is only taken by a world that checks store access, so this answer is the drive's own
            // proof that debug checks are on, and its "from" is where the later read of it starts.
            Assert.That(watch, Is.EqualTo(Ok), notWatched);
            Assert.That(
                TheResultIn(watching).GetProperty("watched").GetString(), Is.EqualTo(TheFirstOrdersWidgets));
            Assert.That(
                TheResultIn(watching).GetProperty("from").GetInt64(),
                Is.EqualTo(TheFirstChangeTheWatchSees),
                "nothing was watched before this");

            Assert.That(ran, Is.EqualTo(Ok), notRun);
            Assert.That(TheTickIn(afterTheRun), Is.EqualTo(TheTickRunTo), "the tick the run-to reached");

            // The change a later call reads of the watch an earlier call set: the tick the order came off the
            // bench and the engine's own step that took it off.
            Assert.That(watched, Is.EqualTo(Ok), changesUnread);
            Assert.That(
                TheResultIn(changes).GetProperty("changes").GetArrayLength(),
                Is.EqualTo(ChangesTheWatchSees),
                "the change the watch saw while the world ran on");
            Assert.That(TheChangeIn(changes).GetProperty("tick").GetInt64(), Is.EqualTo(TheTickTheOrderIsTakenOff));
            Assert.That(TheChangeIn(changes).GetProperty("system").GetString(), Is.EqualTo(TheStepThatRemovesIt));
            Assert.That(
                TheChangeIn(changes).GetProperty("module").GetString(), Is.EqualTo(TheModuleThatOwnsEntities));
            Assert.That(
                TheChangeIn(changes).GetProperty("watched").GetString(), Is.EqualTo(TheFirstOrdersWidgets));
            Assert.That(
                TheChangeIn(changes).GetProperty("now").ValueKind,
                Is.EqualTo(JsonValueKind.Null),
                "an order that is gone has no value left to read");

            Assert.That(stock, Is.EqualTo(Ok), stockUnread);
            Assert.That(TheStateIn(shelves).GetProperty("total").GetInt64(), Is.EqualTo(Shelves));
            Assert.That(TheStateIn(shelves).GetProperty("rows").GetArrayLength(), Is.EqualTo(Shelves));
            Assert.That(TheStateIn(shelves).GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(smallPage, Is.EqualTo(Ok), pageUnread);
            Assert.That(
                TheStateIn(firstTwo).GetProperty("rows").GetArrayLength(), Is.EqualTo(ShelvesInASmallPage));
            Assert.That(
                TheStateIn(firstTwo).GetProperty("next").GetInt32(),
                Is.EqualTo(ShelvesInASmallPage),
                "where the next page starts");

            // Grids can be pictures (.claude/rules/visibility.md): the floor as it stands after the run.
            Assert.That(drawn, Is.EqualTo(Ok), notDrawn);
            Assert.That(image.GetProperty("tick").GetInt32(), Is.EqualTo(TheTickRunTo));
            Assert.That(floor.Width, Is.EqualTo(FloorModule.Width));
            Assert.That(floor.Height, Is.EqualTo(FloorModule.Height));
            Assert.That(floor.Pixels.ToArray(), Is.EqualTo(TheColoursOf(warmth)), "every cell of the floor");

            // The snapshot is the world as the live query saw it: the same bytes, out of the file.
            Assert.That(snapshot, Is.EqualTo(Ok), notTaken);
            Assert.That(inspected, Is.EqualTo(Ok), unreadable);
            Assert.That(saved, Is.EqualTo(TheStateIn(shelves).GetRawText() + "\n"));

            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(
                TheCheckIntervalIn(serving.Folder), Is.EqualTo(CheckedEveryTick), "the drive is a debug run");
        });
    }

    // The stand-in mod's world as the drive reads it: the stockroom a query pages through, the floor a
    // picture is drawn of, the bench whose entities a query and a watch name, and the desk the client's own
    // tunable and command land on. Its page size is the engine's own default, which is the page a saved world
    // is read at as well, so a query of the serve and a query of its snapshot answer the same page.
    private const string TheModsWorld = """
        {
          "formatVersion": 2,
          "name": "testmod:driven-world",
          "modules": [
            { "id": "testmod:stockroom", "version": "1.0.0" },
            { "id": "testmod:workshop-floor", "version": "1.0.0" },
            { "id": "testmod:workbench", "version": "1.0.0" },
            { "id": "testmod:dispatch-desk", "version": "1.0.0" }
          ],
          "seed": 11,
          "ticks": 100,
          "settings": { "checkpointInterval": 1000, "maximumEntities": 16 },
          "assertions": []
        }
        """;

    private string[] TheCallOf(string method) => ["call", method, "--runs", _runs.Path];

    private string[] TheQueryOf(string query) => ["call", "world:query", "--query", query, "--runs", _runs.Path];

    private string[] ThePageOf(string query, int limit) =>
    [
        "call",
        "world:query",
        "--query",
        query,
        "--limit",
        limit.ToString(CultureInfo.InvariantCulture),
        "--runs",
        _runs.Path,
    ];

    private string[] TheRunTo(int tick) =>
        ["call", "world:run-to", "--tick", tick.ToString(CultureInfo.InvariantCulture), "--runs", _runs.Path];

    private string[] TheWatchOfTheFirstOrdersWidgets =>
        ["call", "world:watch", "--query", TheFirstOrdersWidgets, "--runs", _runs.Path];

    private string[] TheSetOfTheModsTunable =>
    [
        "call",
        "world:set-tunable",
        "--tunable",
        TheModsTunable,
        "--type",
        "whole",
        "--value",
        DispatchModule.MostCratesATick.ToString(CultureInfo.InvariantCulture),
        "--runs",
        _runs.Path,
    ];

    private string[] TheSubmitOfTheModsCommand =>
    [
        "call",
        "world:submit-command",
        "--command",
        TheModsCommand,
        "--payload",
        ThePayloadOf(ALaneTheModLeavesAlone, CratesTheOrderSends),
        "--runs",
        _runs.Path,
    ];

    private string[] TheFieldImageOfTheFloor =>
    [
        "call",
        "world:field-image",
        "--store",
        FloorModule.Floor.ToString(),
        "--column",
        FloorModule.WarmthColumn.ToString(CultureInfo.InvariantCulture),
        "--runs",
        _runs.Path,
    ];

    private static string[] TheInspectOf(string snapshot, string query) => ["inspect", snapshot, query, "--json"];

    // The mod's dispatch as the bytes its own byte format reads: the lane, then the crates.
    private static string ThePayloadOf(int lane, long crates)
    {
        Span<byte> payload = stackalloc byte[Dispatch.ByteCount];
        _ = BitConverter.TryWriteBytes(payload, lane);
        _ = BitConverter.TryWriteBytes(payload[sizeof(int)..], crates);
        return Convert.ToHexString(payload);
    }

    private static byte[] TheColoursOf(long[] cells)
    {
        var lowest = cells.Min();
        var highest = cells.Max();
        var pixels = new byte[cells.Length * BytesAPixelRead];
        for (var cell = 0; cell < cells.Length; cell++)
        {
            var colour = FieldRamp.ColourOf(cells[cell], lowest, highest);
            pixels[cell * BytesAPixelRead] = colour.Red;
            pixels[(cell * BytesAPixelRead) + 1] = colour.Green;
            pixels[(cell * BytesAPixelRead) + 2] = colour.Blue;
            pixels[(cell * BytesAPixelRead) + 3] = Opaque;
        }

        return pixels;
    }

    private static JsonElement TheChangeIn(string response) =>
        TheResultIn(response).GetProperty("changes")[TheFirstChangeTheWatchSees];

    private static long TheLaneIn(string response, int lane) =>
        TheStateIn(response).GetProperty("rows")[lane][DispatchModule.CratesColumn].GetInt64();

    private static long TheTickIn(string response) => TheResultIn(response).GetProperty("tick").GetInt64();

    private static JsonElement TheStateIn(string response) => TheResultIn(response).GetProperty("state");

    private static JsonElement TheResultIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").Clone();
    }

    // How often the world the drive ran checked its rules, as the run's own report says: a world built with
    // no interval of its own checks every tick while it checks store access, and nothing otherwise.
    private static int TheCheckIntervalIn(string folder)
    {
        using var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, RunFiles.Report)));
        return report.RootElement.GetProperty("invariants").GetProperty("interval").GetInt32();
    }

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(TheCallOf("host:stop"), out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        TheMod);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheMod);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static ModuleCatalog TheMod => new(
        () => new StockroomModule(),
        () => new FloorModule(),
        () => new OrdersModule(),
        () => new DispatchModule());
}
