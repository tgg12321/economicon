// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a client reads out of a served world: a query of its state as the bounded JSON every other query of
/// this engine answers with, and a watch the world itself holds, so one call sets it and a later call reads
/// the changes it saw with the tick and the system that made each (goal.md, "Claude at the controls").
/// </summary>
public class ServedQueryTests
{
    private const int Ok = 0;
    private const int EngineError = 3;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // The mod's stockroom, the shelf a watch is set on and its one column. A delivery lands on one tick in
    // three, starting with the world's first tick, and puts one crate on the first shelf.
    private const string TheStock = "testmod:stock";
    private const string TheFirstShelf = TheStock + "/0/0";
    private const int Shelves = 4;

    // The first order the mod's bench placed, which is still on the bench these few ticks in.
    private const string TheFirstOrder = "0#1";
    private const int FewTicks = 2;

    // Ticks enough for the stockroom to have delivered four times (ticks 0, 3, 6 and 9).
    private const int TicksOfDeliveries = 10;
    private const int TheDeliveries = 4;

    // A served world keeps the latest tick's sample alone, so by tick 25 the series' older samples live in
    // the merged level above: the answer holds the point that covers ticks 10 to 19 and the sample of tick
    // 24. The engine's own series is there in every world, whichever modules a scenario names.
    private const int TicksPastTheFinestLevel = 25;
    private const string TheCommandsApplied = "metric/engine:commands.applied";
    private const int TheMergedPointAndTheSample = 2;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 20, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // Output is bounded (.claude/rules/visibility.md): a query of a whole store answers the page the host
    // reads at once, with how many rows there are in all.
    [Test]
    public void Query_OfATableStore_AnswersItsRowsWithTheTotal()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var queried = TheBinary(TheQueryOf(TheStock), out var answered, out var refused);
        var exitCode = StopAndWaitFor(serving);

        var state = TheStateIn(answered);
        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(state.GetProperty("query").GetString(), Is.EqualTo(TheStock));
            Assert.That(state.GetProperty("shape").GetString(), Is.EqualTo("store"));
            Assert.That(state.GetProperty("total").GetInt64(), Is.EqualTo(Shelves));
            Assert.That(state.GetProperty("rows").GetArrayLength(), Is.EqualTo(Shelves));
            Assert.That(state.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // How a client asks for the next page: the row the last answer said the next one starts at.
    [Test]
    public void Query_OfATableStoreAtALimit_AnswersThatPageAndWhereTheNextStarts()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var first = TheBinary([.. TheQueryOf(TheStock), "--limit", "2"], out var page, out var refused);
        var next = TheBinary(
            [.. TheQueryOf(TheStock), "--limit", "2", "--from", "2"], out var rest, out var refusedTheRest);
        var exitCode = StopAndWaitFor(serving);

        var firstPage = TheStateIn(page);
        var lastPage = TheStateIn(rest);
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(Ok), refused);
            Assert.That(next, Is.EqualTo(Ok), refusedTheRest);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(firstPage.GetProperty("from").GetInt32(), Is.Zero);
            Assert.That(firstPage.GetProperty("rows").GetArrayLength(), Is.EqualTo(2));
            Assert.That(firstPage.GetProperty("next").GetInt32(), Is.EqualTo(2));
            Assert.That(lastPage.GetProperty("from").GetInt32(), Is.EqualTo(2));
            Assert.That(lastPage.GetProperty("rows").GetArrayLength(), Is.EqualTo(2));
            Assert.That(lastPage.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // An entity is state a mod brought, read by the ID the world handed out, so a client looks at one
    // without knowing which store holds it.
    [Test]
    public void Query_OfAnEntity_AnswersTheComponentsItHolds()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var ran = TheBinary(TheRunTo(FewTicks), out _, out var failed);
        var queried = TheBinary(TheQueryOf(TheFirstOrder), out var answered, out var refused);
        var exitCode = StopAndWaitFor(serving);

        var state = TheStateIn(answered);
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(state.GetProperty("shape").GetString(), Is.EqualTo("entity"));
            Assert.That(state.GetProperty("entity").GetString(), Is.EqualTo(TheFirstOrder));
            Assert.That(state.GetProperty("components").GetArrayLength(), Is.GreaterThan(0));
        });
    }

    // goal.md, Done when: the merged levels are what a reader of a long run sees, and the control API is how
    // an agent reads them. A merged sample says which ticks it covers in place of the one tick a sample has.
    [Test]
    public void Query_OfAMetricSeriesPastTheFinestLevel_AnswersItsMergedPointsBeforeItsSamples()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var ran = TheBinary(TheRunTo(TicksPastTheFinestLevel), out _, out var failed);
        var queried = TheBinary(TheQueryOf(TheCommandsApplied), out var answered, out var refused);
        var exitCode = StopAndWaitFor(serving);

        var state = TheStateIn(answered);
        var samples = state.GetProperty("samples");
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(state.GetProperty("shape").GetString(), Is.EqualTo("series"));
            Assert.That(state.GetProperty("total").GetInt32(), Is.EqualTo(TheMergedPointAndTheSample));
            Assert.That(samples.GetArrayLength(), Is.EqualTo(TheMergedPointAndTheSample));
            Assert.That(samples[0].GetProperty("firstTick").GetInt64(), Is.EqualTo(10));
            Assert.That(samples[0].GetProperty("lastTick").GetInt64(), Is.EqualTo(19));
            Assert.That(samples[0].TryGetProperty("least", out _), Is.True);
            Assert.That(samples[0].TryGetProperty("greatest", out _), Is.True);
            Assert.That(samples[0].TryGetProperty("average", out _), Is.True);
            Assert.That(samples[1].GetProperty("tick").GetInt64(), Is.EqualTo(24));
        });
    }

    // A request is external data: a query of state the world does not hold is refused, in the words every
    // other query of this engine refuses it with, and the world is not touched.
    [TestCase("testmod:no-such-store", "testmod:no-such-store", TestName = "a store the world has not")]
    [TestCase(TheStock + "/9", "no row 9", TestName = "a row the store has not")]
    [TestCase("not a query", "not a query", TestName = "text that is no query at all")]
    public void Query_OfWhatTheWorldCannotAnswer_IsRefusedSayingWhatWasWrong(string query, string says)
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var queried = TheBinary(TheQueryOf(query), out _, out var refused);
        var stillThere = TheBinary(["call", "world:tick", "--runs", _runs.Path], out _, out _);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(EngineError));
            Assert.That(refused, Does.Contain(says));
            Assert.That(refused, Does.Not.Contain("Parameter"), "a client is told what it asked for, not which parameter of the engine was handed it");
            Assert.That(stillThere, Is.EqualTo(Ok), "a refused query leaves the serve answering");
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
    }

    // The watch belongs to the world and not to the connection (goal.md, Decided): the call that sets it
    // ends, and a later call reads what it has seen since, with the tick and the system of each change.
    [Test]
    public void Watch_SetInOneCall_IsReadByALaterCallWithItsTickAndItsSystem()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var watched = TheBinary(TheWatchOf(TheFirstShelf), out var set, out var refused);
        var ran = TheBinary(TheRunTo(1), out _, out var failed);
        var read = TheBinary(["call", "world:watched", "--runs", _runs.Path], out var answered, out var unread);
        var exitCode = StopAndWaitFor(serving);

        var page = TheResultIn(answered);
        var change = page.GetProperty("changes")[0];
        Assert.Multiple(() =>
        {
            Assert.That(watched, Is.EqualTo(Ok), refused);
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(read, Is.EqualTo(Ok), unread);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheResultIn(set).GetProperty("watched").GetString(), Is.EqualTo(TheFirstShelf));
            Assert.That(page.GetProperty("total").GetInt64(), Is.EqualTo(1));
            Assert.That(change.GetProperty("tick").GetInt64(), Is.Zero);
            Assert.That(change.GetProperty("system").GetString(), Is.EqualTo(StockroomModule.System.ToString()));
            Assert.That(change.GetProperty("module").GetString(), Is.EqualTo(StockroomModule.Named));
            Assert.That(change.GetProperty("watched").GetString(), Is.EqualTo(TheFirstShelf));
            Assert.That(change.GetProperty("changed").GetString(), Is.EqualTo(TheFirstShelf));
            Assert.That(change.GetProperty("was").GetString(), Is.EqualTo("0"));
            Assert.That(change.GetProperty("now").GetString(), Is.EqualTo("1"));
        });
    }

    // Where the next change starts, which is what the call that sets a watch answers: a client that reads
    // from there sees the changes its own watch saw and none of what came before it.
    [Test]
    public void Watched_FromWhereTheWatchWasSet_SkipsWhatCameBeforeIt()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        _ = TheBinary(TheWatchOf(TheFirstShelf), out _, out _);
        _ = TheBinary(TheRunTo(TicksOfDeliveries), out _, out var failed);
        var read = TheBinary(
            ["call", "world:watched", "--from", "2", "--limit", "1", "--runs", _runs.Path],
            out var answered,
            out var unread);
        var exitCode = StopAndWaitFor(serving);

        var page = TheResultIn(answered);
        Assert.Multiple(() =>
        {
            Assert.That(read, Is.EqualTo(Ok), unread + failed);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(page.GetProperty("total").GetInt64(), Is.EqualTo(TheDeliveries));
            Assert.That(page.GetProperty("from").GetInt64(), Is.EqualTo(2));
            Assert.That(page.GetProperty("changes").GetArrayLength(), Is.EqualTo(1));
            Assert.That(page.GetProperty("changes")[0].GetProperty("tick").GetInt64(), Is.EqualTo(6));
            Assert.That(page.GetProperty("next").GetInt64(), Is.EqualTo(3));
        });
    }

    // A watch of a whole store is no value to compare, and the world says so rather than watching nothing.
    [Test]
    public void Watch_OfAWholeStore_IsRefusedSayingItCannotBeWatched()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var watched = TheBinary(TheWatchOf(TheStock), out _, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(watched, Is.EqualTo(EngineError));
            Assert.That(refused, Does.Contain("cannot be watched"));
            Assert.That(refused, Does.Not.Contain("Parameter"));
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
    }

    // A picture can only be drawn of a store registered with a width and a height, and a client that asks
    // for one of anything else is told so in the world's words: what the engine named its own parameter is
    // not part of the answer, here as in a refused query.
    [TestCase(TheStock, "no grid shape", TestName = "a table store registered with no grid shape")]
    [TestCase("testmod:order", "is not a table store", TestName = "a store that is no table of columns")]
    public void FieldImage_OfAStoreNoPictureCanBeDrawnOf_IsRefusedSayingWhatWasWrong(string store, string says)
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var drawn = TheBinary(TheFieldImageOf(store), out _, out var refused);
        var stillThere = TheBinary(["call", "world:tick", "--runs", _runs.Path], out _, out _);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.EqualTo(EngineError));
            Assert.That(refused, Does.Contain(store));
            Assert.That(refused, Does.Contain(says));
            Assert.That(refused, Does.Not.Contain("Parameter"));
            Assert.That(stillThere, Is.EqualTo(Ok), "a refused request leaves the serve answering");
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
    }

    // Nothing to read is a page of nothing, not a refusal: a client asks before a change as readily as after.
    [Test]
    public void Watched_WithNoChangeYet_AnswersAPageOfNone()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var read = TheBinary(["call", "world:watched", "--runs", _runs.Path], out var answered, out var unread);
        var exitCode = StopAndWaitFor(serving);

        var page = TheResultIn(answered);
        Assert.Multiple(() =>
        {
            Assert.That(read, Is.EqualTo(Ok), unread);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(page.GetProperty("total").GetInt64(), Is.Zero);
            Assert.That(page.GetProperty("changes").GetArrayLength(), Is.Zero);
            Assert.That(page.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // A snapshot taken over the API is the world as it stood, so the verb that reads a saved world answers
    // the same query with the same bytes the live world answered it with at that tick.
    [Test]
    public void Snapshot_QueriedWithInspect_GivesWhatTheLiveQueryGave()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var ran = TheBinary(TheRunTo(FewTicks), out _, out var failed);
        var queried = TheBinary(TheQueryOf(TheStock), out var live, out var refused);
        var snapshot = TheBinary(["call", "world:snapshot", "--runs", _runs.Path], out var taken, out var notTaken);
        var exitCode = StopAndWaitFor(serving);

        var path = TheResultIn(taken).GetProperty("path").GetString()!;
        var inspected = TheBinary(["inspect", path, TheStock, "--json"], out var saved, out var unreadable);
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(snapshot, Is.EqualTo(Ok), notTaken);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(inspected, Is.EqualTo(Ok), unreadable);
            Assert.That(saved, Is.EqualTo(TheStateIn(live).GetRawText() + "\n"));
        });
    }

    // The stand-in mod's world: its stockroom, whose deliveries a watch sees, and its bench of entities, one
    // of which a query reads. Its page size is the engine's own default, which is the page a saved world is
    // read at as well, so a query of the serve and a query of its snapshot answer the same page.
    private static string TheModsWorld =>
        """
        {
          "formatVersion": 2,
          "name": "testmod:served-queries",
          "modules": [
            { "id": "testmod:stockroom", "version": "1.0.0" },
            { "id": "testmod:workbench", "version": "1.0.0" }
          ],
          "seed": 11,
          "ticks": 10,
          "settings": { "checkpointInterval": 5, "maximumEntities": 16 },
          "assertions": []
        }
        """;

    private string[] TheQueryOf(string query) => ["call", "world:query", "--query", query, "--runs", _runs.Path];

    private string[] TheWatchOf(string query) => ["call", "world:watch", "--query", query, "--runs", _runs.Path];

    private string[] TheFieldImageOf(string store) =>
        ["call", "world:field-image", "--store", store, "--column", "0", "--runs", _runs.Path];

    private string[] TheRunTo(int tick) =>
        ["call", "world:run-to", "--tick", tick.ToString(CultureInfo.InvariantCulture), "--runs", _runs.Path];

    private static JsonElement TheStateIn(string response) => TheResultIn(response).GetProperty("state");

    private static JsonElement TheResultIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").Clone();
    }

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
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

    private static ModuleCatalog TheMod => new(() => new StockroomModule(), () => new OrdersModule());
}
