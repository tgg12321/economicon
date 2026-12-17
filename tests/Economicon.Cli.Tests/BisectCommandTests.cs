// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Testing;
using SampleBasePack;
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
    private const int ContentFaults = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    // What a search refused over content the re-simulations did not load leaves the shell (design 9).
    private const int OverOtherContent = 3;

    // How many defs the sample base pack holds, which is what a recording over it records and a refusal
    // without it names.
    // The ID the sample base pack's manifest declares, which a refusal over it names it by.
    private const string ThePackOfTheRuns = "sample";

    // Where a replay records the engine's simulation version, and a version no engine of this build has.
    private const int SimulationVersionAt = 5;
    private const int AnotherEngineVersion = EngineInfo.SimulationVersion + 1;

    /// <summary>The tick the demo plants its difference in, which lies between two of its checkpoints.</summary>
    private const long ThePlantedTick = 537;

    /// <summary>What the demo checkpoints at, so the bisected interval is the hundred ticks around the plant.</summary>
    private const int TheCheckpointInterval = 100;

    // A run cut short, as a crash or a player who stopped early leaves one: 160 ticks, so its trail holds
    // the checkpoints at ticks 0 and 100 and its own last tick 159, where a 600-tick run holds 0 to 500 and
    // 599. The two share the checkpoints at 0 and 100 and nothing after them.
    private const int TicksOfTheRunCutShort = 160;

    // The plant of the run cut short lands past the last checkpoint the trails share, so both of the shared
    // checkpoints hold the same hash and only the ticks the trails say nothing about differ.
    private const long TheRunCutShortPlantsAfterTick = 149;
    private const long ThePartingTickOfTheRunCutShort = TheRunCutShortPlantsAfterTick + 1;

    // The last tick the run cut short hashed, which is as far as it and a longer run can be compared.
    private const long TheLastTickBothRunsHashed = TicksOfTheRunCutShort - 1;

    // What the plant command carries in the shipped files: the table store's row moved, or nothing at all.
    private const string ThePlantedPayload = "01000000";
    private const string TheUnplantedPayload = "00000000";

    // The first tick of both re-simulations, so the throw lands as soon as either run is played back.
    private const long TheBurningTick = 0;

    // No system of the demo splits its work, so each run and each re-simulation gets the one calling thread.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    // The only store the demo's plant moves, and so the only one a bisect of the two files names.
    private static readonly string[] TheLedgerOnly = ["engine:desync-ledger"];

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
    /// entity named rather than a row, pinned so the shape stays what a tool reads. It runs on a clock that
    /// stands still, so the time the report carries is nought on every machine and in every run and the
    /// golden file stays a statement about the shape.
    /// </summary>
    [Test]
    public void Bisect_OfRunsThatPartWaysInAComponent_ReportsTheTickTheStoreTheEntityAndTheIntervalSearched()
    {
        var unplanted = TheRunOf("desync-off.json");
        var planted = TheRunOf("desync-component.json");

        var code = TheBinary(
            [unplanted, planted, "--json"],
            ModuleCatalog.OfTheEngine,
            new FakeClock(Now, microsecondsPerReading: 0),
            out var output,
            out var error);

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
    /// What the bisect took, beside the counts the goal bounds and with no budget of its own (goal.md,
    /// Performance): a desync report is read long after the two runs were sent, so whoever reads it can tell
    /// a search of a few hundred ticks from one that walked for an hour. The bug this catches is the field
    /// going missing from the report, or carrying a negative span from two clock readings taken the wrong
    /// way round.
    /// </summary>
    [Test]
    public void Bisect_OfRunsThatPartWays_ReportsWhatTheSearchTook()
    {
        var unplanted = TheRunOf("desync-off.json");
        var planted = TheRunOf("desync-component.json");

        var code = TheBinary([unplanted, planted, "--json"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(
                TheReport(output).GetProperty("milliseconds").GetInt64(),
                Is.GreaterThanOrEqualTo(0),
                "what the trail comparison, both re-simulations and the diff together took");
        });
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

    /// <summary>
    /// A run cut short bisected against a full-length one. Their trails agree at every checkpoint they share
    /// and say nothing past the shorter run's own last tick, so the comparison is bounded by that tick rather
    /// than answered from the trails: the bug this catches is bisect exiting 0 with no divergence for two
    /// runs that really do part ways after the last checkpoint they have in common, which is what a run cut
    /// short by a crash looks like.
    /// </summary>
    [Test]
    public void Bisect_OfARunCutShortAgainstALongerRunThatPartWaysPastTheirSharedCheckpoints_NamesThatTick()
    {
        using var files = ScenarioFolder.Create();
        var whole = TheRunOf("desync-off.json");
        var cutShort = TheRunCutShortOf(files, "desync-table-cut-short", ThePlantedPayload);

        var code = TheBinary([whole, cutShort, "--json"], out var output, out var error);

        var report = TheReport(output);
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(ThePartingTickOfTheRunCutShort));
            Assert.That(TheStoresOf(report), Is.EqualTo(TheLedgerOnly));
            Assert.That(
                report.GetProperty("intervalTo").GetInt64(),
                Is.EqualTo(TheLastTickBothRunsHashed),
                "the last tick both runs hashed, which is as far as the comparison could go");
        });
    }

    /// <summary>
    /// A run cut short bisected against a full-length one it agrees with. "They do not part ways" can only
    /// be said of the ticks both runs ran, so the report names the tick it compared to: the bug this catches
    /// is an answer that reads as though the longer run's remaining ticks had been compared too.
    /// </summary>
    [Test]
    public void Bisect_OfARunCutShortAgainstALongerRunThatAgrees_SaysTheLastTickBothRunsRan()
    {
        using var files = ScenarioFolder.Create();
        var whole = TheRunOf("desync-off.json");
        var cutShort = TheRunCutShortOf(files, "desync-off-cut-short", TheUnplantedPayload);

        var code = TheBinary([whole, cutShort], out var output, out var error);
        var json = TheBinary([whole, cutShort, "--json"], out var reported, out _);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(json, Is.EqualTo(Ok));
            Assert.That(output, Does.Contain("do not part ways"));
            Assert.That(
                output,
                Does.Contain(TheLastTickBothRunsHashed.ToString(CultureInfo.InvariantCulture)),
                "the tick the comparison reached");
            Assert.That(
                TheReport(reported).GetProperty("intervalTo").GetInt64(),
                Is.EqualTo(TheLastTickBothRunsHashed));
        });
    }

    /// <summary>
    /// The same pair of worlds as two runs of the same length, where the trails cover both runs whole and the
    /// shorter one's last tick is a checkpoint they share: the answer is the tick the longer comparison gives,
    /// so the report does not depend on how long the run it is held against happened to be.
    /// </summary>
    [Test]
    public void Bisect_OfTwoRunsCutShortThatPartWays_NamesTheSameTickAsAgainstALongerRun()
    {
        using var files = ScenarioFolder.Create();
        var unplanted = TheRunCutShortOf(files, "desync-off-cut-short", TheUnplantedPayload);
        var planted = TheRunCutShortOf(files, "desync-table-cut-short", ThePlantedPayload);

        var code = TheBinary([unplanted, planted, "--json"], out var output, out var error);

        var report = TheReport(output);
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(ThePartingTickOfTheRunCutShort));
            Assert.That(TheStoresOf(report), Is.EqualTo(TheLedgerOnly));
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
            [unplanted, planted],
            new ModuleCatalog(() => new BurningDesyncModule(TheBurningTick)),
            TimeProvider.System,
            out _,
            out var error);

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

    /// <summary>
    /// Two recordings of a world built from a content pack. A recording holds dense IDs and never the defs
    /// they stand for, so both re-simulations the search runs need the pack the runs read; named on the
    /// command line, the search gets as far as the tick the two part ways at.
    /// </summary>
    [Test]
    public void Bisect_OfTwoRunsOverAPack_GivenThatPack_NamesTheTickTheyPartWaysAt()
    {
        using var files = ScenarioFolder.Create();
        var planted = TheRunOverThePackOf(files, "desync-table-over-a-pack", ThePlantedPayload);
        var unplanted = TheRunOverThePackOf(files, "desync-off-over-a-pack", TheUnplantedPayload);

        var code = TheBinary(
            [planted, unplanted, "--pack", BasePack.Folder, "--json"], out var output, out var error);

        var report = TheReport(output);
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(ThePartingTickOfTheRunCutShort));
            Assert.That(TheStoresOf(report), Is.EqualTo(TheLedgerOnly));
            Assert.That(report.GetProperty("reSimulations").GetInt32(), Is.EqualTo(2), "both ran again");
        });
    }

    // The same two runs with no pack named: the first re-simulation is refused before a world is built,
    // naming the pack the recordings read and that the search has it not, rather than parting ways
    // everywhere. A search refused over content left unloaded leaves the code econ replay leaves for it.
    [Test]
    public void Bisect_OfTwoRunsOverAPack_GivenNoPack_RefusesNamingThePackItHasNot()
    {
        using var files = ScenarioFolder.Create();
        var planted = TheRunOverThePackOf(files, "desync-table-no-pack", ThePlantedPayload);
        var unplanted = TheRunOverThePackOf(files, "desync-off-no-pack", TheUnplantedPayload);

        var code = TheBinary([planted, unplanted], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(OverOtherContent));
            Assert.That(error, Does.Contain("content"));
            Assert.That(error, Does.Contain(ThePackOfTheRuns), "the pack the recordings read");
        });
    }

    // A folder that is no pack is the command line's fault and is said as one, before either run is read
    // back as a world.
    [Test]
    public void Bisect_GivenAFolderThatIsNoPack_SaysTheFaultAndReadsNoContent()
    {
        using var files = ScenarioFolder.Create();
        var planted = TheRunOverThePackOf(files, "desync-table-bad-pack", ThePlantedPayload);
        var unplanted = TheRunOverThePackOf(files, "desync-off-bad-pack", TheUnplantedPayload);

        var code = TheBinary([planted, unplanted, "--pack", files.Path], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ContentFaults));
            Assert.That(error, Does.Contain("so no content was read"));
        });
    }

    /// <summary>
    /// The run cut short, with the sample base pack named under scenario format 3: the same world and the
    /// same plant, built over content, so what a playback of it needs is content as well as a module list.
    /// </summary>
    private string TheRunOverThePackOf(ScenarioFolder files, string name, string payload)
    {
        var file = files.Write(FormattableString.Invariant($$"""
            {
              "formatVersion": 3,
              "name": "engine:{{name}}",
              "packs": ["{{BasePack.Folder.Replace('\\', '/')}}"],
              "modules": [
                { "id": "engine:desync-demo", "version": "1.0.0" },
                { "id": "sample:base", "version": "1.0.0" },
                { "id": "engine:defs", "version": "1.0.0" }
              ],
              "seed": 1,
              "ticks": {{TicksOfTheRunCutShort}},
              "slots": 1,
              "settings": {
                "checkpointInterval": {{TheCheckpointInterval}},
                "maximumEntities": 4,
                "pageSize": 20
              },
              "commands": [
                {
                  "slot": 0,
                  "afterTick": {{TheRunCutShortPlantsAfterTick}},
                  "type": "engine:desync-plant",
                  "payload": "{{payload}}"
                }
              ]
            }
            """));
        return TheRunOfTheFileAt(file);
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

    private static string[] TheStoresOf(JsonElement report) =>
        [.. report.GetProperty("stores").EnumerateArray().Select(store => store.GetString() ?? string.Empty)];

    /// <summary>
    /// A run of the demo cut to <see cref="TicksOfTheRunCutShort"/> ticks, which <c>econ run</c> has no
    /// option for: the shipped files' modules, seed, slots and settings, their plant command moved to
    /// <see cref="TheRunCutShortPlantsAfterTick"/>, and no assertions, which the shipped files make about a
    /// tick this run never reaches.
    /// </summary>
    private string TheRunCutShortOf(ScenarioFolder files, string name, string payload)
    {
        var file = files.Write(FormattableString.Invariant($$"""
            {
              "formatVersion": 2,
              "name": "engine:{{name}}",
              "modules": [{ "id": "engine:desync-demo", "version": "1.0.0" }],
              "seed": 1,
              "ticks": {{TicksOfTheRunCutShort}},
              "slots": 1,
              "settings": {
                "checkpointInterval": {{TheCheckpointInterval}},
                "maximumEntities": 4,
                "pageSize": 20
              },
              "commands": [
                {
                  "slot": 0,
                  "afterTick": {{TheRunCutShortPlantsAfterTick}},
                  "type": "engine:desync-plant",
                  "payload": "{{payload}}"
                }
              ]
            }
            """));
        return TheRunOfTheFileAt(file);
    }

    private static string ShippedPath(string file) =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", file);

    // The folder a run of the shipped scenario recorded itself into, which is what a player would send.
    private string TheRunOf(string file) => TheRunOfTheFileAt(ShippedPath(file));

    private string TheRunOfTheFileAt(string file)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["run", file, "--runs", _runs.Path, "--threads", OneThread, "--json"],
            written,
            problems,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);
        Assert.That((code, problems.ToString()), Is.EqualTo((Ok, string.Empty)));
        return JsonDocument.Parse(written.ToString()).RootElement.GetProperty("folder").GetString()!;
    }

    private static int TheBinary(string[] args, out string output, out string error) =>
        TheBinary(args, ModuleCatalog.OfTheEngine, TimeProvider.System, out output, out error);

    private static int TheBinary(
        string[] args, ModuleCatalog catalog, TimeProvider clock, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["bisect", .. args, "--threads", OneThread],
            written,
            problems,
            clock,
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }
}
