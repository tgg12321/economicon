// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The three scenarios the desync demo ships: one that plants nothing, one that plants a difference in a
/// table store's row and one that plants it in an entity's component, all at the same tick between two
/// checkpoints. They differ in that one plant and in nothing else, so a diff of two of their snapshots and a
/// bisect over their hash trails have exactly one difference to find (work/m2-diff-bisect/goal.md, The
/// desync demo).
/// </summary>
public class DesyncDemoScenarioTests
{
    private const int Ok = 0;

    // The tick the plant lands in: the command is submitted after the tick before it, because the turn delay
    // is one tick.
    private const long ThePlantedTick = 537;

    // What the shipped files checkpoint at, which ThePlantedTick is deliberately not a multiple of: the
    // difference appears between two checkpoints, which is the whole point of bisecting for it.
    private const int TheCheckpointInterval = 100;

    // No system of the demo splits its work, so each run is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    // The one module the three files name, which the binary's own catalog must have at that version.
    private static readonly string[] TheDesyncDemoModule = ["engine:desync-demo"];

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    /// <summary>The three shipped files, as they are published beside the binary.</summary>
    private static string[] TheShippedFiles =>
        ["desync-off.json", "desync-table.json", "desync-component.json"];

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    [TestCase("desync-off.json", "engine:desync-off")]
    [TestCase("desync-table.json", "engine:desync-table")]
    [TestCase("desync-component.json", "engine:desync-component")]
    public void AShippedDesyncScenario_NamesTheModuleOfTheBinarysOwnCatalog(string file, string name)
    {
        var scenario = ScenarioFile.ReadFrom(ShippedPath(file));

        var modules = ModuleCatalog.OfTheEngine.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name.ToString(), Is.EqualTo(name));
            Assert.That(modules.Select(module => module.Id.ToString()), Is.EqualTo(TheDesyncDemoModule));
            Assert.That(scenario.Settings.CheckpointInterval, Is.EqualTo(TheCheckpointInterval));
            Assert.That(ThePlantedTick % TheCheckpointInterval, Is.Not.Zero);
        });
    }

    /// <summary>
    /// The three files are one scenario with one thing changed: every field but what each plants, and the
    /// name that is a scenario's identity rather than a setting, is the same text in all three. The bug this
    /// catches is a demo whose files drifted apart - a different seed, tick count or checkpoint interval
    /// would move the hash trails for a reason that has nothing to do with the planted difference.
    /// </summary>
    [Test]
    public void TheShippedDesyncScenarios_DifferOnlyInWhatTheyPlant()
    {
        var files = TheShippedFiles.Select(file => WithoutTheNameAndThePlant(ShippedPath(file))).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(files[1], Is.EqualTo(files[0]));
            Assert.That(files[2], Is.EqualTo(files[0]));
            Assert.That(TheShippedFiles.Select(ThePlantOf), Is.Unique);
        });
    }

    /// <summary>
    /// Each file as it is shipped: every claim holds, so the run passes with the exit code the owner checks
    /// it by. The ledger rows the files claim are the rows neither plant touches, so all three claim the
    /// same numbers.
    /// </summary>
    [TestCase("desync-off.json")]
    [TestCase("desync-table.json")]
    [TestCase("desync-component.json")]
    public void Run_OfAShippedDesyncScenario_ExitsZeroAndPasses(string file)
    {
        var exitCode = TheVerbsText(ShippedPath(file), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("Pass"));
        });
    }

    /// <summary>
    /// The planted difference is in the world's state and only from the tick it was planted in: with the
    /// three files checkpointed at every tick, a planted run's hash trail is the unplanted run's up to the
    /// tick before the plant and differs from the planted tick to the end. The bug this catches is a plant
    /// that never reached the state, or one a later tick undoes, either of which would leave the demo with
    /// nothing for a diff or a bisect to find.
    /// </summary>
    [TestCase("desync-table.json")]
    [TestCase("desync-component.json")]
    public void Run_OfAPlantedDesyncScenario_HashesAsTheUnplantedRunUntilThePlantedTick(string file)
    {
        var unplanted = TheHashOfEveryTickOf("desync-off.json");

        var planted = TheHashOfEveryTickOf(file);

        Assert.Multiple(() =>
        {
            Assert.That(
                planted.Where(tick => tick.Key < ThePlantedTick),
                Is.EqualTo(unplanted.Where(tick => tick.Key < ThePlantedTick)),
                "a tick before the plant hashed differently");
            Assert.That(
                planted.Keys.Where(tick => tick >= ThePlantedTick)
                    .Where(tick => SameHash(planted[tick], unplanted[tick])),
                Is.Empty,
                "a tick from the plant on hashed the same");
        });
    }

    /// <summary>
    /// The shipped files hash only every hundredth tick, so the planted tick itself is not in a trail the
    /// run writes: finding it means bisecting between the checkpoint before it and the one after.
    /// </summary>
    [Test]
    public void Run_OfTheShippedDesyncScenarios_TrailsNoTickThePlantLandsIn()
    {
        var unplanted = TheHashTrailOf(ShippedPath("desync-off.json"));
        var planted = TheHashTrailOf(ShippedPath("desync-table.json"));

        Assert.Multiple(() =>
        {
            Assert.That(unplanted.Keys, Does.Not.Contain(ThePlantedTick));
            Assert.That(unplanted.Keys, Is.EqualTo(planted.Keys));
            Assert.That(
                planted.Keys.Where(tick => tick < ThePlantedTick)
                    .Where(tick => !SameHash(planted[tick], unplanted[tick])),
                Is.Empty);
            Assert.That(
                planted.Keys.Where(tick => tick > ThePlantedTick)
                    .Where(tick => SameHash(planted[tick], unplanted[tick])),
                Is.Empty);
        });
    }

    private static bool SameHash(string one, string other) =>
        string.Equals(one, other, StringComparison.Ordinal);

    private static string ShippedPath(string file) =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", file);

    // The file's text with the two things that tell the three apart taken out: its name and the one command
    // it plants with.
    private static string WithoutTheNameAndThePlant(string path)
    {
        var file = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
        file.Remove("name");
        file["commands"]!.AsArray()[0]!.AsObject().Remove("payload");
        return file.ToJsonString();
    }

    private static string ThePlantOf(string file) =>
        JsonNode.Parse(File.ReadAllBytes(ShippedPath(file)))!["commands"]![0]!["payload"]!.GetValue<string>();

    private static JsonElement TheReportOf(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    // Every tick of a run's hash trail and the hash it left, which the shipped files write a hundred ticks
    // apart and a copy checkpointed at every tick writes for all of them.
    private Dictionary<long, string> TheHashTrailOf(string path)
    {
        RunTheVerb(path, out var folder, out var error);
        Assert.That(error, Is.Empty);
        return TheReportOf(folder).GetProperty("hashTrail").EnumerateArray().ToDictionary(
            entry => entry.GetProperty("tick").GetInt64(),
            entry => entry.GetProperty("hash").GetString() ?? string.Empty);
    }

    private Dictionary<long, string> TheHashOfEveryTickOf(string file) =>
        TheHashTrailOf(_scenarios.Write(CheckpointedAtEveryTick(ShippedPath(file))));

    // The shipped file with its checkpoint interval alone changed: the trail then holds every tick, so the
    // tick a difference first appears in can be read off it without bisecting for it.
    private static string CheckpointedAtEveryTick(string path)
    {
        var file = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
        file["settings"]!["checkpointInterval"] = 1;
        return file.ToJsonString();
    }

    private int RunTheVerb(string path, out string folder, out string error)
    {
        var exitCode = TheVerbsText(path, out var output, out error, "--json");
        folder = JsonDocument.Parse(output).RootElement.GetProperty("folder").GetString()!;
        return exitCode;
    }

    private int TheVerbsText(string path, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread, .. options],
            written,
            problems,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
