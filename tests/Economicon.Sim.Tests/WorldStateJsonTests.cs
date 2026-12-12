// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// A state query is how an agent looks at a running world, so its answer must be bounded (visibility rule:
// compact by default, with a total and a way to page) and must read the same in every language.
public class WorldStateJsonTests
{
    private const string Ledger = "test:ledger";

    private const string Coin = "test:coin";

    private const int Rows = 5;

    private const int AMillion = 1_000_000;

    // goal.md: a query of a million-row store answers in at most this.
    private const double BudgetMilliseconds = 100;

    private const string TheFirstPage = """
        {"query":"test:ledger","shape":"store","store":"test:ledger","columns":["long","Fixed64","ContentRef","long"],"total":5,"from":0,"rows":[[0,0.5000000000,-1,0],[1,1.5000000000,1,2]],"next":2}
        """;

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 2, largestPageSize: 100);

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
    public void Write_AStoreThatHoldsNoRowsAndColumns_IsRefusedNamingIt()
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, Coin, Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain(Coin).And.Contain("no table of rows"));
    }

    [TestCase("test:ledger/7#1")]
    [TestCase("7#1")]
    [TestCase("metric/test:ticks")]
    public void Write_AQueryThatIsNotAboutATablesRows_IsRefusedNamingIt(string query)
    {
        using var host = new WorldHost();
        var world = ALedgerOf(host, Rows);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, query, Limits.FirstPage));
        Assert.That(refusal.Message, Does.Contain(query));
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

    private static World ALedgerOf(WorldHost host, int rows)
    {
        var world = host.Build([new LedgerModule(new NamespacedId(Ledger), rows)]);
        world.Advance();

        return world;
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

        public void Register(ModuleBuilder builder)
        {
            var table = builder.AddTableStore(
                store, rows, typeof(long), typeof(Fixed64), typeof(ContentRef), typeof(long));

            // A world holds its components beside its tables, and a query about one is answered elsewhere.
            _ = builder.AddComponent<long>(new NamespacedId(Coin));
            builder.AddSystem(
                new SystemDeclaration(
                    new NamespacedId("test:fill-the-ledger"), SystemPhase.Update, new FillingTheLedger(table))
                {
                    Writes = [store],
                });
        }
    }

    private sealed class FillingTheLedger(TableStore table) : ISystem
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
        }
    }
}
