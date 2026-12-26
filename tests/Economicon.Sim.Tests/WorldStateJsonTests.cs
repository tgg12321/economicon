// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// A state query is how an agent looks at a running world, so its answer must be bounded (visibility rule:
// compact by default, with a total and a way to page) and must read the same in every language.
public class WorldStateJsonTests
{
    [Test]
    public void Write_UnsignedComponentFields_PrintsTheirUnsignedValues()
    {
        using var host = new WorldHost();
        Component<ulong> wide = null!;
        Component<uint> medium = null!;
        Component<ushort> small = null!;
        Component<byte> tiny = null!;
        Archetype shape = null!;
        var world = host.Build([new RegisteringModule("test:unsigned", builder =>
        {
            wide = builder.AddComponent<ulong>(new NamespacedId("test:wide"));
            medium = builder.AddComponent<uint>(new NamespacedId("test:medium"));
            small = builder.AddComponent<ushort>(new NamespacedId("test:small"));
            tiny = builder.AddComponent<byte>(new NamespacedId("test:tiny"));
            shape = builder.AddArchetype(wide, medium, small, tiny);
            var entities = builder.AddQuery(wide);
            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("test:decrement"), SystemPhase.Update, new ContextSystem((in SystemContext context) =>
                {
                    foreach (var rows in entities)
                    {
                        wide.Write(rows)[0]--;
                    }
                }))
            {
                Writes = [new NamespacedId("test:wide")],
            });
        })]);
        var staged = world.EntityTables.Stage(shape);
        wide.Stage(staged, ulong.MaxValue);
        medium.Stage(staged, uint.MaxValue);
        small.Stage(staged, ushort.MaxValue);
        tiny.Stage(staged, byte.MaxValue);
        var entity = StructuralChanges.Apply(world, [], staged)[0];

        using var answer = JsonDocument.Parse(JsonOf(world, entity.ToString(), StateLimits.Of(4, 4).FirstPage));
        var values = answer.RootElement.GetProperty("components").EnumerateArray()
            .Select(component => component.GetProperty("values")[0].GetUInt64()).ToArray();

        world.Watch(StateQuery.OfAField(new NamespacedId("test:wide"), entity, 0));
        world.Advance();
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(values, Is.EqualTo(new ulong[] { uint.MaxValue, ushort.MaxValue, byte.MaxValue, ulong.MaxValue }));
            Assert.That(world.WatchedChangesLogged, Is.EqualTo(2));
            Assert.That(world.GetWatchedChange(0).ToString(), Does.EndWith("18446744073709551615 -> 18446744073709551614"));
            Assert.That(world.GetWatchedChange(1).Was, Is.EqualTo(world.GetWatchedChange(0).Now));
        });
    }

    [Test]
    public void Write_MaximumPageSizeFromSecondRow_ReturnsRemainingRowsWithoutNextPage()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        var page = StatePage.Of(StateLimits.Of(1, int.MaxValue), from: 1, limit: int.MaxValue);

        using var answer = JsonDocument.Parse(JsonOf(world, Ledger, page));

        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("rows").GetArrayLength(), Is.EqualTo(Rows - 1));
            Assert.That(answer.RootElement.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    private const string Ledger = "test:ledger";

    private const string Coin = "test:coin";

    private const string Cargo = "test:cargo";

    private const string Hauls = "test:hauls";

    // The IDs the world's own allocator gives the three entities ALedgerOf spawns, in that order: the slot
    // and the reuse counter. ALedgerOf checks it got these.
    private const string Carrier = "0#1";

    private const string Hauler = "1#1";

    private const string Minter = "2#1";

    private const int Rows = 5;

    private const int AMillion = 1_000_000;

    // goal.md: a query of a million-row store answers in at most this.
    private const double BudgetMilliseconds = 100;

    private const string TheFirstPage = """
        {"query":"test:ledger","shape":"store","store":"test:ledger","columns":["long","Fixed64","ContentRef","long"],"total":5,"from":0,"rows":[[0,0.5000000000,-1,0],[1,1.5000000000,1,2]],"next":2}
        """;

    private const string TheHauler = """
        {"query":"1#1","shape":"entity","entity":"1#1","total":2,"from":0,"components":[{"store":"test:cargo","columns":["long","Fixed64","ContentRef","EntityId"],"values":[3,3.5000000000,-1,"0#1"]},{"store":"test:coin","columns":["long"],"values":[7]}],"next":null}
        """;

    // Every series of the world the ledger is in: the module's own and the three the engine registers, in
    // the order the instruments were created, with the samples each of them holds said once.
    private const string EveryMetricSeries = """
        {"query":"metrics","shape":"metrics","total":4,"from":0,"samples":2,"metrics":[{"series":"test:hauls"},{"series":"engine:commands.applied"},{"series":"engine:commands.rejected"},{"series":"engine:events.published"}],"next":null}
        """;

    private const string TheHauls = """
        {"query":"metric/test:hauls","shape":"series","series":"test:hauls","total":2,"from":0,"samples":[{"tick":0,"value":1},{"tick":1,"value":2}],"next":null}
        """;

    // The world's sampler holds eight samples, so after twenty-five ticks the series' oldest ten samples
    // have merged into one point of the level above and the eight latest are still a sample each. The ticks
    // between them, 10 to 16, are in no sample of the answer: the point that covers them also covers ticks
    // the samples do, and a history reads a tick once.
    private const int TicksPastTheFinestLevel = 25;

    private const string TheHaulsOverMergedLevels = """
        {"query":"metric/test:hauls","shape":"series","series":"test:hauls","total":9,"from":0,"samples":[{"firstTick":0,"lastTick":9,"least":1,"greatest":10,"average":5},{"tick":17,"value":18},{"tick":18,"value":19},{"tick":19,"value":20},{"tick":20,"value":21},{"tick":21,"value":22},{"tick":22,"value":23},{"tick":23,"value":24},{"tick":24,"value":25}],"next":null}
        """;

    private static readonly Fixed64 ThreeAndAHalf = (Fixed64)7 / (Fixed64)2;

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 2, largestPageSize: 100);

    // What one reading of the systems test's clock moves it on by. The clock counts microseconds
    // (FakeTime.Frequency), so one of its units is a thousand of the nanoseconds the answer is written in.
    private const long StepOfTheClock = 10;

    private const long NanosecondsPerClockUnit = 1_000;

    // How many ticks ALedgerOf runs, which is how many of them the world holds its systems' times for.
    private const int TicksOfTheLedger = 2;

    [Test]
    public void Write_AStore_WritesTheFirstPageWithTheTotalAndTheRowToAskNextFor()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(JsonOf(world, Ledger, Limits.FirstPage), Is.EqualTo(TheFirstPage));
    }

    [Test]
    public void Write_TheLastPageOfAStore_AsksForNoNextRow()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(
            JsonOf(world, Ledger, StatePage.Of(Limits, from: 4, limit: null)),
            Is.EqualTo("""
                {"query":"test:ledger","shape":"store","store":"test:ledger","columns":["long","Fixed64","ContentRef","long"],"total":5,"from":4,"rows":[[4,4.5000000000,4,8]],"next":null}
                """));
    }

    [Test]
    public void Write_ACallersOwnLimit_WritesThatManyRows()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(
            JsonOf(world, Ledger, StatePage.Of(Limits, from: 0, limit: 4)),
            Is.EqualTo("""
                {"query":"test:ledger","shape":"store","store":"test:ledger","columns":["long","Fixed64","ContentRef","long"],"total":5,"from":0,"rows":[[0,0.5000000000,-1,0],[1,1.5000000000,1,2],[2,2.5000000000,2,4],[3,3.5000000000,3,6]],"next":4}
                """));
    }

    [Test]
    public void Write_EveryPageOfAStore_GivesEachRowOnceFromTheFirstUpward()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(EveryRowByWalkingThePages(world), Is.EqualTo(new long[] { 0, 1, 2, 3, 4 }));
    }

    [Test]
    public void Write_ARowOfAStore_WritesItsValuesAndNothingAboutPaging()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(
            JsonOf(world, Ledger + "/3", Limits.FirstPage),
            Is.EqualTo("""
                {"query":"test:ledger/3","shape":"row","store":"test:ledger","columns":["long","Fixed64","ContentRef","long"],"row":3,"values":[3,3.5000000000,3,6]}
                """));
    }

    [TestCase(0, "long", "3")]
    [TestCase(1, "Fixed64", "3.5000000000")]
    [TestCase(2, "ContentRef", "3")]
    [TestCase(3, "long", "6")]
    public void Write_AFieldOfARow_WritesTheOneValueAndTheKindItIs(int field, string type, string value)
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        var query = FormattableString.Invariant($"{Ledger}/3/{field}");

        Assert.That(
            JsonOf(world, query, Limits.FirstPage),
            Is.EqualTo(FormattableString.Invariant(
                $$"""{"query":"{{query}}","shape":"field","store":"test:ledger","row":3,"field":{{field}},"type":"{{type}}","value":{{value}}}""")));
    }

    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Write_AStore_WritesTheSameBytesWhateverTheCulture(string culture)
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        using var holding = new WhileTheCultureIs(culture);

        Assert.That(JsonOf(world, Ledger, Limits.FirstPage), Is.EqualTo(TheFirstPage));
    }

    [Test]
    public void Write_AStoreWhereNumbersReadDifferently_WritesThePointAndTheMinusAnyway()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        using var holding = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());

        Assert.That(JsonOf(world, Ledger, Limits.FirstPage), Is.EqualTo(TheFirstPage));
    }

    [Test]
    public void Write_APageStartingPastTheLastRow_IsRefusedNamingIt()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(world, Ledger, StatePage.Of(Limits, from: 5, limit: null)));
        Assert.That(refusal.Message, Does.Contain("5").And.Contain(Ledger));
    }

    [Test]
    public void Write_ARowTheStoreDoesNotHave_IsRefusedNamingIt()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(world, Ledger + "/5", Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain("5").And.Contain(Ledger));
    }

    [Test]
    public void Write_AFieldTheRowDoesNotHave_IsRefusedNamingIt()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(world, Ledger + "/3/4", Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain("4"));
    }

    [Test]
    public void Write_AStoreTheWorldDoesNotHave_IsRefusedNamingIt()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, "test:nothing", Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain("test:nothing"));
    }

    [Test]
    public void Write_EveryRowOfAStoreThatIsAnEntityComponent_IsRefusedSayingWhichKindItIs()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, Coin, Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain(Coin).And.Contain("entity component"));
    }

    [Test]
    public void Write_AnEntity_WritesEveryComponentItIsInWithItsFields()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(JsonOf(world, Hauler, Limits.FirstPage), Is.EqualTo(TheHauler));
    }

    [Test]
    public void Write_ACallersOwnLimitOnAnEntity_WritesThatManyComponentsAndTheOneToAskNextFor()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(
            JsonOf(world, Hauler, StatePage.Of(Limits, from: 0, limit: 1)),
            Is.EqualTo("""
                {"query":"1#1","shape":"entity","entity":"1#1","total":2,"from":0,"components":[{"store":"test:cargo","columns":["long","Fixed64","ContentRef","EntityId"],"values":[3,3.5000000000,-1,"0#1"]}],"next":1}
                """));
    }

    [Test]
    public void Write_TheLastPageOfAnEntitysComponents_AsksForNoNextComponent()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(
            JsonOf(world, Hauler, StatePage.Of(Limits, from: 1, limit: null)),
            Is.EqualTo("""
                {"query":"1#1","shape":"entity","entity":"1#1","total":2,"from":1,"components":[{"store":"test:coin","columns":["long"],"values":[7]}],"next":null}
                """));
    }

    [Test]
    public void Write_AnEntityOfAComponent_WritesItsValuesAndTheEntityTheyAreOf()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(
            JsonOf(world, Cargo + "/" + Hauler, Limits.FirstPage),
            Is.EqualTo("""
                {"query":"test:cargo/1#1","shape":"row","store":"test:cargo","columns":["long","Fixed64","ContentRef","EntityId"],"entity":"1#1","values":[3,3.5000000000,-1,"0#1"]}
                """));
    }

    [TestCase(0, "long", "3")]
    [TestCase(1, "Fixed64", "3.5000000000")]
    [TestCase(2, "ContentRef", "-1")]
    [TestCase(3, "EntityId", "\"0#1\"")]
    public void Write_AFieldOfAnEntitysComponent_WritesTheOneValueAndTheKindItIs(
        int field, string type, string value)
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        var query = FormattableString.Invariant($"{Cargo}/{Hauler}/{field}");

        Assert.That(
            JsonOf(world, query, Limits.FirstPage),
            Is.EqualTo(FormattableString.Invariant(
                $$"""{"query":"{{query}}","shape":"field","store":"test:cargo","entity":"1#1","field":{{field}},"type":"{{type}}","value":{{value}}}""")));
    }

    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Write_AnEntity_WritesTheSameBytesWhateverTheCulture(string culture)
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        using var holding = new WhileTheCultureIs(culture);

        Assert.That(JsonOf(world, Hauler, Limits.FirstPage), Is.EqualTo(TheHauler));
    }

    [Test]
    public void Write_AnEntityTheWorldDoesNotHave_IsRefusedNamingItAndHowManyAreAlive()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, "9#1", Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain("9#1").And.Contain("3"));
    }

    [Test]
    public void Write_AnEntityThatIsNotInTheComponentNamed_IsRefusedNamingBoth()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, Cargo + "/" + Minter, Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain(Minter).And.Contain(Cargo));
    }

    [Test]
    public void Write_AFieldTheEntitysComponentDoesNotHave_IsRefusedNamingIt()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(world, Cargo + "/" + Hauler + "/4", Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain("4").And.Contain(Cargo));
    }

    [Test]
    public void Write_ARowOfAnEntityComponent_IsRefusedSayingItIsAComponent()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, Cargo + "/0", Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain(Cargo).And.Contain("entity component"));
    }

    [Test]
    public void Write_AnEntityOfATableStore_IsRefusedSayingItIsATableStore()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, Ledger + "/" + Hauler, Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain(Ledger).And.Contain("table store"));
    }

    // A world's own store of entity IDs is neither a table of rows nor a component of entities, so neither
    // shape names anything in it.
    [TestCase("engine:entity-ids/0/0")]
    [TestCase("engine:entity-ids/1#1")]
    public void Write_ARowOrAnEntityOfTheWorldsStoreOfEntityIds_IsRefusedSayingItIsNeitherKind(string query)
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, query, Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain("engine:entity-ids").And.Contain("neither"));
    }

    [Test]
    public void Write_AMetricSeries_WritesItsSamplesWithTheTicksTheyAreOf()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(JsonOf(world, "metric/" + Hauls, Limits.FirstPage), Is.EqualTo(TheHauls));
    }

    // goal.md, Plots: a reader has to know which series there are before it can plot one, and the listing is
    // read at a tick boundary like every other answer. The engine's own series and a module's stand in it
    // side by side, in the order the instruments were created.
    [Test]
    public void Write_EveryMetricSeriesOfAWorld_ListsThemWithHowLongAHistoryEachHolds()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(
            JsonOf(world, "metrics", StatePage.Of(Limits, from: 0, limit: 8)),
            Is.EqualTo(EveryMetricSeries));
    }

    // goal.md, Profiler view: a profiler screen shows the systems grouped by the module that brought them,
    // so the grouping is the answer's own and not something a reader has to work out. The modules come in
    // the order their first system runs and each module's systems in run order, which is one order on every
    // machine.
    [Test]
    public void Write_EverySystemOfAWorld_GroupsThemUnderTheModuleThatBroughtEach()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        using var answer = JsonDocument.Parse(
            JsonOf(world, "systems", StatePage.Of(Limits, from: 0, limit: 100)));

        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("shape").GetString(), Is.EqualTo("systems"));
            Assert.That(answer.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(world.SystemCount));
            Assert.That(ModulesAndSystemsIn(answer.RootElement), Is.EqualTo(EverySystemGroupedByModule(world)));
        });
    }

    // Every system of the world under its module, as the answer writes it: one entry per system, so a
    // system listed under the wrong module or left out of the listing shows up as a different sequence.
    private static List<string> ModulesAndSystemsIn(JsonElement answer)
    {
        var listed = new List<string>();
        foreach (var module in answer.GetProperty("modules").EnumerateArray())
        {
            foreach (var system in module.GetProperty("systems").EnumerateArray())
            {
                listed.Add(module.GetProperty("module").GetString() + " " + system.GetProperty("system").GetString());
            }
        }

        return listed;
    }

    // The same sequence read off the world itself: the modules in the order their first system runs, each
    // module's systems in run order.
    private static List<string> EverySystemGroupedByModule(World world)
    {
        var listed = new List<string>();
        var modules = new List<string>();
        for (var order = 0; order < world.SystemCount; order++)
        {
            var module = world.GetModule(order).ToString();
            if (!modules.Contains(module))
            {
                modules.Add(module);
            }
        }

        foreach (var module in modules)
        {
            for (var order = 0; order < world.SystemCount; order++)
            {
                if (string.Equals(world.GetModule(order).ToString(), module, StringComparison.Ordinal))
                {
                    listed.Add(module + " " + world.GetSystem(order));
                }
            }
        }

        return listed;
    }

    // Every reading of this world's clock moves it on by the same step, so every tick of every system cost
    // the same and a system's latest, middle and worst tick are one number: what the answer says a system
    // cost is then the world's own reading and not whatever the machine was doing.
    [Test]
    public void Write_EverySystemOfAWorld_SaysWhatItsLatestMiddleAndWorstTickCost()
    {
        using var host = new WorldHost(clockStep: StepOfTheClock);
        var world = ALedgerOf(host, Rows);
        var kept = world.GetSystemTime(0, world.TimedTickCount - 1) * NanosecondsPerClockUnit;

        using var answer = JsonDocument.Parse(
            JsonOf(world, "systems", StatePage.Of(Limits, from: 0, limit: 100)));

        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("ticksTimed").GetInt32(), Is.EqualTo(TicksOfTheLedger));
            Assert.That(kept, Is.GreaterThan(0), "the world timed its systems on a clock that moved");
            Assert.That(TimesIn(answer.RootElement), Has.Count.EqualTo(world.SystemCount));
            Assert.That(TimesIn(answer.RootElement), Has.All.EqualTo((kept, kept, kept)));
        });
    }

    private static List<(long Latest, long Median, long Worst)> TimesIn(JsonElement answer)
    {
        var times = new List<(long, long, long)>();
        foreach (var module in answer.GetProperty("modules").EnumerateArray())
        {
            foreach (var system in module.GetProperty("systems").EnumerateArray())
            {
                times.Add((
                    system.GetProperty("latestNanoseconds").GetInt64(),
                    system.GetProperty("medianNanoseconds").GetInt64(),
                    system.GetProperty("worstNanoseconds").GetInt64()));
            }
        }

        return times;
    }

    // A world whose one system costs more on every tick than on the one before: the three numbers then have
    // to come from three different ticks, so an answer that read the latest tick for all of them, or took the
    // wrong one for the middle, cannot pass.
    [Test]
    public void Write_ASystemWhoseTicksCostDifferentAmounts_SaysTheLatestTheMiddleAndTheLongestOfThem()
    {
        using var host = new WorldHost();
        var world = host.Build([ASystemThatCostsMoreEachTick(host)]);
        world.Advance();
        world.Advance();
        world.Advance();

        using var answer = JsonDocument.Parse(
            JsonOf(world, "systems", StatePage.Of(Limits, from: 0, limit: 100)));

        Assert.That(
            TimesIn(answer.RootElement),
            Has.Member((
                3 * StepOfTheClock * NanosecondsPerClockUnit,
                2 * StepOfTheClock * NanosecondsPerClockUnit,
                3 * StepOfTheClock * NanosecondsPerClockUnit)));
    }

    // The module of that world: one system which moves the test's clock on by one step more on every tick
    // than on the tick before, so the ticks it is timed over cost 1, 2 and 3 steps.
    private static RegisteringModule ASystemThatCostsMoreEachTick(WorldHost host) =>
        new("test:costly", builder => builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId("test:costing"),
                SystemPhase.Update,
                new ContextSystem((in SystemContext context) =>
                    host.Time.Timestamp += (context.Tick + 1) * StepOfTheClock))));

    [Test]
    public void Write_ACallersOwnLimitOnTheSystemListing_WritesThatManyAndTheOneToAskNextFor()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        using var page = JsonDocument.Parse(
            JsonOf(world, "systems", StatePage.Of(Limits, from: 0, limit: 1)));

        Assert.Multiple(() =>
        {
            Assert.That(ModulesAndSystemsIn(page.RootElement), Has.Count.EqualTo(1));
            Assert.That(page.RootElement.GetProperty("next").GetInt32(), Is.EqualTo(1));
        });
    }

    [Test]
    public void Write_ACallersOwnLimitOnTheMetricSeriesListing_WritesThatManyAndTheOneToAskNextFor()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        using var page = JsonDocument.Parse(
            JsonOf(world, "metrics", StatePage.Of(Limits, from: 0, limit: 1)));

        Assert.Multiple(() =>
        {
            Assert.That(page.RootElement.GetProperty("metrics").GetArrayLength(), Is.EqualTo(1));
            Assert.That(page.RootElement.GetProperty("next").GetInt32(), Is.EqualTo(1));
        });
    }

    [Test]
    public void Write_ACallersOwnLimitOnAMetricSeries_WritesThatManySamplesAndTheOneToAskNextFor()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        Assert.That(
            JsonOf(world, "metric/" + Hauls, StatePage.Of(Limits, from: 0, limit: 1)),
            Is.EqualTo("""
                {"query":"metric/test:hauls","shape":"series","series":"test:hauls","total":2,"from":0,"samples":[{"tick":0,"value":1}],"next":1}
                """));
    }

    // goal.md, Done when: what the merged levels are for. A sample of one tick keeps the tick and the value
    // it was sampled at; a merged one says which ticks it spans and what the samples over them came to.
    [Test]
    public void Write_AMetricSeriesWhoseOlderSamplesHaveMerged_WritesTheMergedPointsBeforeTheSamples()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        Advanced(world, TicksPastTheFinestLevel - 2);

        Assert.That(
            JsonOf(world, "metric/" + Hauls, StatePage.Of(Limits, from: 0, limit: 9)),
            Is.EqualTo(TheHaulsOverMergedLevels));
    }

    [Test]
    public void Write_APageOfAMetricSeriesWhoseOlderSamplesHaveMerged_CountsTheMergedPointsInTheTotal()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        Advanced(world, TicksPastTheFinestLevel - 2);

        Assert.That(
            JsonOf(world, "metric/" + Hauls, StatePage.Of(Limits, from: 0, limit: 2)),
            Is.EqualTo("""
                {"query":"metric/test:hauls","shape":"series","series":"test:hauls","total":9,"from":0,"samples":[{"firstTick":0,"lastTick":9,"least":1,"greatest":10,"average":5},{"tick":17,"value":18}],"next":2}
                """));
    }

    // A world that has never ticked has sampled nothing, and a page of nothing is as bounded as any other.
    [Test]
    public void Write_AMetricSeriesWithNoSamples_WritesAnEmptyPageAndNoNext()
    {
        using var host = new WorldHost();
        var world = host.Build([new LedgerModule(new NamespacedId(Ledger), Rows)]);

        Assert.That(
            JsonOf(world, "metric/" + Hauls, Limits.FirstPage),
            Is.EqualTo("""
                {"query":"metric/test:hauls","shape":"series","series":"test:hauls","total":0,"from":0,"samples":[],"next":null}
                """));
    }

    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Write_AMetricSeries_WritesTheSameBytesWhateverTheCulture(string culture)
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);
        using var holding = new WhileTheCultureIs(culture);

        Assert.That(JsonOf(world, "metric/" + Hauls, Limits.FirstPage), Is.EqualTo(TheHauls));
    }

    [Test]
    public void Write_AMetricSeriesTheWorldDoesNotHave_IsRefusedNamingItAndTheOnesItHas()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, "metric/test:nothing", Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain("test:nothing").And.Contain("engine:"));
    }

    [Test]
    public void Write_APageStartingPastTheLastSample_IsRefusedNamingIt()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(world, "metric/" + Hauls, StatePage.Of(Limits, from: 2, limit: null)));
        Assert.That(refusal.Message, Does.Contain("2").And.Contain(Hauls));
    }

    [Test]
    public void Write_AStoreOfAMillionRows_GivesOneDefaultPageAndTheTotalInsideTheBudget()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, AMillion);
        var limits = StateLimits.Of(defaultPageSize: 20, largestPageSize: 500);
        _ = JsonOf(world, Ledger, limits.FirstPage);

        var clock = Stopwatch.StartNew();
        var json = JsonOf(world, Ledger, limits.FirstPage);
        var took = clock.Elapsed;

        using var answer = JsonDocument.Parse(json);
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"A default page of {AMillion} rows took {took.TotalMilliseconds:F3} ms."));
        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(AMillion));
            Assert.That(answer.RootElement.GetProperty("rows").GetArrayLength(), Is.EqualTo(20));
            Assert.That(answer.RootElement.GetProperty("next").GetInt32(), Is.EqualTo(20));
            Assert.That(took.TotalMilliseconds, Is.LessThan(BudgetMilliseconds));
        });
    }

    // The table beside three entities: one that carries goods for nobody, one that carries them for the
    // first, and one that holds a coin and no cargo. An ID can only come from the world's own allocator, so
    // the second is staged after the first is alive and holds the ID that came back.
    /// <summary>Advances the world the given number of ticks, each sampling its series.</summary>
    private static void Advanced(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    private static World ALedgerOf(WorldHost host, int rows)
    {
        var module = new LedgerModule(new NamespacedId(Ledger), rows);
        var world = host.Build([module]);
        var carrier = Spawned(world, module, new Carried(2, Fixed64.One, ContentRef.Of(4), default), coins: 5);
        var hauler = Spawned(world, module, new Carried(3, ThreeAndAHalf, ContentRef.None, carrier), coins: 7);
        var staged = world.EntityTables.Stage(module.Minting);
        module.Coins.Stage(staged, 11);
        var minter = StructuralChanges.Apply(world, [], staged)[0];
        Assert.That(
            new[] { carrier.ToString(), hauler.ToString(), minter.ToString() },
            Is.EqualTo(new[] { Carrier, Hauler, Minter }));

        world.Advance();
        world.Advance();

        return world;
    }

    private static EntityId Spawned(World world, LedgerModule module, Carried cargo, long coins)
    {
        var staged = world.EntityTables.Stage(module.Hauling);
        module.Cargoes.Stage(staged, cargo);
        module.Coins.Stage(staged, coins);

        return StructuralChanges.Apply(world, [], staged)[0];
    }

    private static string JsonOf(World world, string query, StatePage page)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(query, out var parsed), Is.Null, query);
        using var output = new MemoryStream();
        WorldStateJson.Write(world, parsed, page, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    // Asking for page after page the way a reader does: start at the first row, then at the row each answer
    // says the next page starts at, until an answer names none.
    private static List<long> EveryRowByWalkingThePages(World world)
    {
        var rows = new List<long>();
        for (int? from = 0; from is { } row;)
        {
            using var page = JsonDocument.Parse(JsonOf(world, Ledger, StatePage.Of(Limits, row, limit: null)));
            rows.AddRange(page.RootElement.GetProperty("rows").EnumerateArray().Select(each => each[0].GetInt64()));
            var next = page.RootElement.GetProperty("next");
            from = next.ValueKind == JsonValueKind.Null ? null : next.GetInt32();
        }

        return rows;
    }

    // One table store of each kind a column can hold, and a system that fills it: the count of a row, its
    // price, the good it is about and its weight.
    private sealed class LedgerModule(NamespacedId store, int rows) : IModule
    {
        public NamespacedId Id { get; } = new("test:ledgers");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public Component<Carried> Cargoes { get; private set; } = null!;

        public Component<long> Coins { get; private set; } = null!;

        public Archetype Hauling { get; private set; } = null!;

        public Archetype Minting { get; private set; } = null!;

        public void Register(ModuleBuilder builder)
        {
            var table = builder.AddTableStore(
                store, rows, typeof(long), typeof(Fixed64), typeof(ContentRef), typeof(long));

            // A world holds components of entities and series of samples beside its tables; a query names
            // one of those the same way it names a row.
            Cargoes = builder.AddComponent<Carried>(new NamespacedId(Cargo));
            Coins = builder.AddComponent<long>(new NamespacedId(Coin));
            Hauling = builder.AddArchetype(Cargoes, Coins);
            Minting = builder.AddArchetype(Coins);
            var hauls = builder.Metrics.CreateMeter("test:hauling").CreateCounter<long>(Hauls);
            builder.AddSystem(
                new SystemDeclaration(
                    new NamespacedId("test:fill-the-ledger"),
                    SystemPhase.Update,
                    new FillingTheLedger(table, hauls))
                {
                    Writes = [store],
                });
        }
    }

    // What an entity of this world carries: one field of every kind a component can hold, the last of them
    // the entity it carries for.
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Carried(long Count, Fixed64 Price, ContentRef Good, EntityId Carrier);

    private sealed class FillingTheLedger(TableStore table, Counter<long> hauls) : ISystem
    {
        private static readonly Fixed64 Half = Fixed64.One / (Fixed64)2;

        public void Run(in SystemContext context)
        {
            var counts = table.Write<long>(0);
            var prices = table.Write<Fixed64>(1);
            var goods = table.Write<ContentRef>(2);
            var weights = table.Write<long>(3);
            for (var row = 0; row < counts.Length; row++)
            {
                counts[row] = row;
                prices[row] = (Fixed64)row + Half;
                goods[row] = row == 0 ? default : ContentRef.Of(row);
                weights[row] = row * 2;
            }

            hauls.Add(context.Tick + 1);
        }
    }
}
