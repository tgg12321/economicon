// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bisect &lt;run&gt; &lt;run&gt;</c> answers for two recordings of the desync demo: the tick
/// they first part ways at, the stores that differ there and the row or entity and field inside them, found
/// from the two files alone, and nothing at all for two recordings of the same run (work/m2-diff-bisect/goal.md,
/// Bisecting two runs).
/// </summary>
[TestFixture]
internal sealed class BisectCommandTests
{
    private const int Ok = 0;
    private const int DifferencesFound = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    // Where a replay records the engine's simulation version, and a version no engine of this build has.
    private const int SimulationVersionAt = 5;
    private const int AnotherEngineVersion = EngineInfo.SimulationVersion + 1;

    /// <summary>The tick the demo plants its difference in, which lies between two of its checkpoints.</summary>
    private const long ThePlantedTick = 537;

    /// <summary>What the demo checkpoints at, so the bisected interval is the hundred ticks around the plant.</summary>
    private const int TheCheckpointInterval = 100;

    // The first tick of both re-simulations, so the throw lands as soon as either run is played back.
    private const long TheBurningTick = 0;

    // No system of the demo splits its work, so each run and each re-simulation gets the one calling thread.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Bisect_OfTwoRecordingsOfTheSameRun_ReportsNoDivergenceAndExitsZero()
    {
        var first = TheRunOf("desync-off.json");
        var second = TheRunOf("desync-off.json");

        var code = TheBinary([first, second], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain("do not part ways"));
            Assert.That(output, Does.Contain("every 100 ticks"));
        });
    }

    [Test]
    public void Bisect_OfRunsThatPartWaysInATableStore_NamesTheTickTheStoreAndTheRow()
    {
        var unplanted = TheRunOf("desync-off.json");
        var planted = TheRunOf("desync-table.json");

        var code = TheBinary([unplanted, planted], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(output, Does.Contain("part ways at tick 537"));
            Assert.That(output, Does.Contain("engine:desync-ledger"));
            Assert.That(output, Does.Contain("row 2"));
            Assert.That(output, Does.Contain("Re-simulated 2 runs: 538 ticks of the first"));
        });
    }

    /// <summary>
    /// The report a desync bundle is read by: every field the goal asks of it, with the planted component's
    /// entity named rather than a row, pinned so the shape stays what a tool reads.
    /// </summary>
    [Test]
    public void Bisect_OfRunsThatPartWaysInAComponent_ReportsTheTickTheStoreTheEntityAndTheIntervalSearched()
    {
        var unplanted = TheRunOf("desync-off.json");
        var planted = TheRunOf("desync-component.json");

        var code = TheBinary([unplanted, planted, "--json"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(TheReport(output).GetProperty("tick").GetInt64(), Is.EqualTo(ThePlantedTick));
            Assert.That(
                TheReport(output).GetProperty("checkpointInterval").GetInt32(),
                Is.EqualTo(TheCheckpointInterval));
            Assert.That(
                TheReport(output).GetProperty("reSimulations").GetInt32(),
                Is.EqualTo(2),
                "one re-simulation of each run and no other");
        });
        Golden.Verify(output, "BisectJson");
    }

    /// <summary>
    /// The interval the trails pointed at holds the planted tick: the checkpoint before the plant agreed and
    /// the one after it differed, which is the search the two re-simulations walk.
    /// </summary>
    [Test]
    public void Bisect_OfRunsThatPartWays_SearchedTheIntervalThePlantedTickLiesIn()
    {
        var unplanted = TheRunOf("desync-off.json");
        var planted = TheRunOf("desync-table.json");

        TheBinary([unplanted, planted, "--json"], out var output, out var error);

        var report = TheReport(output);
        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(report.GetProperty("intervalFrom").GetInt64(), Is.LessThanOrEqualTo(ThePlantedTick));
            Assert.That(report.GetProperty("intervalTo").GetInt64(), Is.GreaterThan(ThePlantedTick));
        });
    }

    [Test]
    public void Bisect_OfOneRunOnly_IsRefusedWithTheUsage()
    {
        var code = TheBinary([TheRunOf("desync-off.json")], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("Usage: econ bisect <run> <run>"));
        });
    }

    [Test]
    public void Bisect_OfAFolderThatHasNoRecording_SaysSoWithThePath()
    {
        var code = TheBinary([_runs.Path, TheRunOf("desync-off.json")], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("Cannot read the replay"));
            Assert.That(error, Does.Contain("replay.erpl"));
        });
    }

    /// <summary>
    /// A recording this build cannot play back at all: the refusal comes from reading the replay, so bisect
    /// says which version recorded it and which one is asking, and leaves the shell a usage error - the two
    /// files are not a pair this engine can compare, not a fault of the engine's own.
    /// </summary>
    [Test]
    public void Bisect_OfARunRecordedByAnotherEngineVersion_SaysBothVersionsAndExitsTwo()
    {
        var unplanted = TheReplayOfAnotherEngineVersion(TheRunOf("desync-off.json"));
        var planted = TheRunOf("desync-table.json");

        var code = TheBinary([unplanted, planted], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError), error);
            Assert.That(error, Does.Contain("Cannot compare the two runs"));
            Assert.That(error, Does.Contain(AnotherEngineVersion.ToString(CultureInfo.InvariantCulture)));
        });
    }

    /// <summary>
    /// A system that throws while the two runs are re-simulated is the engine's own fault and not a pair of
    /// files that cannot be compared: the shell is left the code the verb documents for one, with the system
    /// that threw named.
    /// </summary>
    [Test]
    public void Bisect_OfRunsWhoseSystemThrowsWhileTheyAreReSimulated_NamesTheSystemAndExitsThree()
    {
        var unplanted = TheRunOf("desync-off.json");
        var planted = TheRunOf("desync-table.json");

        var code = TheBinary(
            [unplanted, planted], new ModuleCatalog(() => new BurningDesyncModule(TheBurningTick)), out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError), error);
            Assert.That(error, Does.Contain("Engine error while re-simulating"));
            Assert.That(error, Does.Contain(BurningDesyncModule.Said));
        });
    }

    /// <summary>
    /// The worlds at the split are the evidence a report cannot carry: written as snapshots, they are read
    /// back by <c>econ diff</c>, which finds exactly the difference bisect named (work/m2-diff-bisect/goal.md,
    /// Snapshots at the split).
    /// </summary>
    [Test]
    public void Bisect_AskedForTheWorldsAtTheSplit_WritesTwoSnapshotsThatDiffFindsTheSameDifferenceIn()
    {
        var unplanted = TheRunOf("desync-off.json");
        var planted = TheRunOf("desync-table.json");
        var into = Path.Combine(_runs.Path, "split");

        var code = TheBinary([unplanted, planted, "--snapshots", into, "--json"], out var output, out var error);

        var written = TheReport(output).GetProperty("snapshots");
        var diffed = TheDiffOf(
            written.GetProperty("first").GetString()!,
            written.GetProperty("second").GetString()!,
            out var difference,
            out var diffProblem);
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(diffed, Is.EqualTo(DifferencesFound), diffProblem);
            Assert.That(
                TheReport(difference).GetRawText(),
                Is.EqualTo(TheReport(output).GetProperty("differences").GetRawText()));
        });
    }

    [Test]
    public void Bisect_AskedForTheWorldsOfRunsThatDoNotPartWays_WritesNoSnapshotAndSaysSo()
    {
        var first = TheRunOf("desync-off.json");
        var second = TheRunOf("desync-off.json");
        var into = Path.Combine(_runs.Path, "split");

        var code = TheBinary([first, second, "--snapshots", into, "--json"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(TheReport(output).GetProperty("snapshots").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(Directory.GetFiles(into), Is.Empty);
        });
    }

    /// <summary>
    /// The folder is made before either run is read, so a path that cannot hold the two worlds is refused as
    /// the command line it is and not after minutes of re-simulation.
    /// </summary>
    [Test]
    public void Bisect_AskedToWriteTheWorldsWhereAFileStands_SaysSoWithThePathAndExitsTwo()
    {
        var folder = Path.Combine(_runs.Path, "split");
        Directory.CreateDirectory(folder);
        var into = Path.Combine(folder, "world.snapshot");
        File.WriteAllText(into, string.Empty);

        var code = TheBinary(
            [_runs.Path, _runs.Path, "--snapshots", into], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("Cannot write the snapshots"));
            Assert.That(error, Does.Contain(into));
        });
    }

    private static int TheDiffOf(string first, string second, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["diff", first, second, "--json"], written, problems, TimeProvider.System, ModuleCatalog.OfTheEngine);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }

    private static string TheReplayOfAnotherEngineVersion(string folder)
    {
        var file = Path.Combine(folder, "replay.erpl");
        var bytes = File.ReadAllBytes(file);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(SimulationVersionAt), AnotherEngineVersion);
        File.WriteAllBytes(file, bytes);
        return folder;
    }

    private static JsonElement TheReport(string output) => JsonDocument.Parse(output).RootElement;

    private static string ShippedPath(string file) =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", file);

    // The folder a run of the shipped scenario recorded itself into, which is what a player would send.
    private string TheRunOf(string file)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["run", ShippedPath(file), "--runs", _runs.Path, "--threads", OneThread, "--json"],
            written,
            problems,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);
        Assert.That((code, problems.ToString()), Is.EqualTo((Ok, string.Empty)));
        return JsonDocument.Parse(written.ToString()).RootElement.GetProperty("folder").GetString()!;
    }

    private static int TheBinary(string[] args, out string output, out string error) =>
        TheBinary(args, ModuleCatalog.OfTheEngine, out output, out error);

    private static int TheBinary(string[] args, ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["bisect", .. args, "--threads", OneThread],
            written,
            problems,
            TimeProvider.System,
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }
}
