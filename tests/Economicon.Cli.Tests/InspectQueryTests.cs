// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Economicon.Persistence;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ inspect &lt;snapshot&gt; &lt;query&gt;</c> answers: the same bytes the public call answers
/// the query with on the saved world, bounded by the page the command line asked for, as text as well as
/// JSON; and what it does with a query the snapshot holds nothing of.
/// </summary>
[TestFixture]
internal sealed class InspectQueryTests
{
    private const int Ok = 0;
    private const int NothingInTheSnapshot = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;
    private const int ChunkSizeBytes = 256;
    private const int FewTicks = 4;
    private const int WidgetsInspectedATick = 8;

    [Test]
    public void Inspect_OfAQueryWithJson_WritesWhatThePublicCallWrites()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary([path, "testmod:desk", "--json"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Is.EqualTo(ThePublicCallsAnswer(path, "testmod:desk", from: 0, limit: null)));
        });
    }

    [TestCase("testmod:desk/0")]
    [TestCase("testmod:desk/0/0")]
    [TestCase("testmod:floor")]
    public void Inspect_OfEveryShapeOfQueryWithJson_WritesWhatThePublicCallWrites(string query)
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary([path, query, "--json"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Is.EqualTo(ThePublicCallsAnswer(path, query, from: 0, limit: null)));
        });
    }

    /// <summary>
    /// The mod's own shelves as the snapshot answer decodes them, pinned: every shelf holds one crate more
    /// than the shelf before it for each delivery the run made, which is what the mod's own system put
    /// there. The bug this catches is a snapshot answer that is accepted and well shaped but carries the
    /// wrong rows, columns or values of a mod's store - which the tests that compare it with another answer
    /// of the same code cannot see.
    /// </summary>
    [Test]
    public void Inspect_OfTheModsStockroom_PrintsTheCratesItsOwnDeliveriesPutOnEveryShelf()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary([path, "testmod:stock", "--json"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Is.EqualTo(TheModsShelvesAsTheyAreAnswered + "\n"));
        });
    }

    [Test]
    public void Inspect_OfAQueryAtAPage_AnswersThatPageAlone()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary([path, "testmod:floor", "--json", "--limit", "2", "--from", "2"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Is.EqualTo(ThePublicCallsAnswer(path, "testmod:floor", from: 2, limit: 2)));
            Assert.That(output, Does.Contain("\"from\":2"));
            Assert.That(output, Does.Contain("\"next\":4"));
        });
    }

    [Test]
    public void Inspect_OfAQueryAsText_PrintsTheAnswerWithItsTotalAndNextPage()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary([path, "testmod:floor", "--limit", "2"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain("query testmod:floor"));
            Assert.That(output, Does.Contain("store testmod:floor"));
            Assert.That(output, Does.Contain("rows (showing 1 to 2)"));
            Assert.That(output, Does.Contain("next 2"));
        });
    }

    [TestCase("testmod:nothing", TestName = "a store the snapshot has not")]
    [TestCase("testmod:desk/9999", TestName = "a row the store has not")]
    [TestCase("testmod:desk/0/9", TestName = "a field the row has not")]
    [TestCase("metric/testmod:crates", TestName = "a metric series, which no snapshot holds")]
    public void Inspect_OfAQueryTheSnapshotHoldsNothingOf_ExitsOne_SayingWhatItHasNot(string query)
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary([path, query, "--json"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(NothingInTheSnapshot));
            Assert.That(error, Is.Not.Empty);
            Assert.That(output, Is.Empty);
        });
    }

    [TestCase("testmod:desk/x")]
    [TestCase("testmod:desk//0")]
    [TestCase("metric")]
    public void Inspect_OfAMalformedQuery_ExitsTwo_SayingWhatAQueryLooksLike(string query)
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary([path, query], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(query));
            Assert.That(error, Does.Contain("Usage:"));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Inspect_OfAQueryWithFewerEntitiesThanTheSnapshotHandedOut_ExitsThree_SayingTheBound()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary([path, "testmod:desk", "--entities", "1"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("1"));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Inspect_OfAQueryOnASnapshotNoModuleOfTheCatalogRegistered_ExitsThree_NamingTheStore()
    {
        using var folder = SnapshotFolder.Create();
        using var world = new ModWorld(withTheMod: false);
        world.Advance(FewTicks);
        var path = folder.Write("game-pack.snapshot", world.World, ChunkSizeBytes);

        var code = TheBinary([path, "engine:tunables"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("engine:tunables"));
            Assert.That(output, Is.Empty);
        });
    }

    // The mod's four shelves after the two deliveries four ticks hold, as the snapshot answer prints them:
    // shelf 0 took a crate each delivery, shelf 1 two, and so on, which is the mod's own rule.
    private const string TheModsShelvesAsTheyAreAnswered =
        """{"query":"testmod:stock","shape":"store","store":"testmod:stock","columns":["long"],"total":4,"from":0,"rows":[[2],[4],[6],[8]],"next":null}""";

    // The mod's own world, four ticks in: the stores a snapshot of it holds are the ones its modules
    // registered, and the catalog the binary is handed holds exactly those modules.
    private static string TheSnapshotOfTheModsWorld(SnapshotFolder folder)
    {
        using var world = new ModWorld();
        world.Advance(FewTicks);
        return folder.Write("world.snapshot", world.World, ChunkSizeBytes);
    }

    private static ModuleCatalog TheModsCatalog() =>
        new(
            () => new DispatchModule(),
            () => new OrdersModule(),
            () => new FloorModule(),
            () => new StockroomModule(),
            () => new InspectionModule(WidgetsInspectedATick));

    // The answer the public call writes for the same snapshot, query and page, which is what the verb prints.
    private static string ThePublicCallsAnswer(string path, string query, int from, int? limit)
    {
        using var into = new ModWorld();
        using var file = File.OpenRead(path);
        var saved = SavedWorld.ReadFrom(file, 1 << 28, SnapshotBounds.MostUncompressedBytes);
        using var written = new MemoryStream();
        _ = StateQuery.ReasonItIsNotAQuery(query, out var asked);
        SavedWorldStateJson.Write(
            saved,
            into.World,
            asked,
            StatePage.Of(SnapshotBounds.TheLimits, from, limit),
            written);
        return Encoding.UTF8.GetString(written.ToArray()) + "\n";
    }

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["inspect", .. args], written, problems, TimeProvider.System, TheModsCatalog());
        output = written.ToString();
        error = problems.ToString();
        return code;
    }
}
