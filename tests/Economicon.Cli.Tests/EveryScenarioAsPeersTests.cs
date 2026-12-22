// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// Every scenario file the repo ships - the engine's beside the binary and the stand-in mod's beside its own
/// assembly - played as 2 and as 4 peers of one game in one process
/// (work/m2-multi-peer-checks/goal.md, Done when, "The multi-peer CI job"). This is the in-process twin of
/// the workflow's multi-peer job: the job plays the engine's files through the binary on three operating
/// systems, and this plays the same set and the mod's through the verb itself. Both find the files
/// themselves, so a scenario shipped later is played with nothing to change.
/// </summary>
/// <remarks>
/// Every test that starts peers is slow-tier, as every multi-peer run in this goal is. The mod's files are
/// part of the set here; what only the mod proves - its own command type from two player slots, and a peer
/// holding the mod at another version - is held to in <see cref="TestModPeersTests"/>.
/// </remarks>
public class EveryScenarioAsPeersTests
{
    private const int Ok = 0;

    // Two worker threads and not the eight some of the files ask for: the hosted runners this also runs on
    // have four logical CPUs, and four peers of one of those files on one thread each takes minutes.
    private const string TwoThreads = "2";

    // How many ticks ahead a peered run submits its orders, which the goal names as the count every scenario
    // is played at. A peered run of the binary always uses the longest delay the session carries, so this
    // holds the reported delay to that one and fails if a run ever plays at a shorter one.
    private const int TheLongestTurnDelay = 2;

    // The peer counts the goal names for every shipped scenario.
    private static readonly int[] PeerCountsTheGoalNames = [2, 4];

    // The two files the sample scene ships, one per content variant. Named here rather than searched for,
    // so a file renamed or no longer published is a failure and not a silently smaller sweep.
    private static readonly string[] TheSampleScenesScenarioFiles =
        ["sample-scene-modded.json", "sample-scene.json"];

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 21, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    /// <summary>Where the engine ships its scenario files, as they are published beside the binary.</summary>
    private static string TheEnginesScenarioFolder => Path.Combine(AppContext.BaseDirectory, "scenarios");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    /// <summary>
    /// The guard of the case source below: both halves of the set are found where they are shipped, so a
    /// sweep that found no file fails here instead of passing as an empty one. The workflow's job fails the
    /// same way when it finds no scenario file.
    /// </summary>
    [Test]
    public void TheScenariosTheRepoShips_AreFoundWhereTheyAreShipped()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TheScenariosTheEngineShips(), Is.Not.Empty);
            Assert.That(ModScenarios.Files(), Is.Not.Empty);
        });
    }

    /// <summary>
    /// The set the sweep plays holds both content loads the goal names: a scenario that loads the base pack
    /// on its own, and one that loads another pack over it. A folder that lost either file would still sweep
    /// green - every file still in it would still play - so the two loads the peers must agree on are held to
    /// here by the packs the files name.
    /// </summary>
    [Test]
    public void TheScenariosTheRepoShips_LoadTheBasePackAloneAndWithAPackOverIt()
    {
        var basePack = Path.GetFullPath(BasePack.Folder);
        var loadsOverTheBasePack = TheScenariosTheEngineShips()
            .Select(file => ScenarioFile.ReadFrom(file).Packs)
            .Where(packs => packs.Count > 0 && string.Equals(packs[0], basePack, StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                loadsOverTheBasePack.Where(packs => packs.Count == 1),
                Is.Not.Empty,
                "no shipped scenario loads the base pack on its own");
            Assert.That(
                loadsOverTheBasePack.Where(packs => packs.Count > 1),
                Is.Not.Empty,
                "no shipped scenario loads another pack over the base pack");
        });
    }

    /// <summary>
    /// Both content variants of the sample scene - the world the sample's window and its captures draw - are
    /// in the set the sweep plays, each at every peer count the goal names. A folder or a copy rule that
    /// stopped shipping either file would leave the rendered sample with no multi-peer check at all, and
    /// every other file still in the folder would sweep green regardless.
    /// </summary>
    [Test]
    public void TheSweep_PlaysBothContentVariantsOfTheSampleScene_AtEveryPeerCount()
    {
        var played = EveryScenarioAsTwoAndFourPeers()
            .Select(played => (Path.GetFileName((string)played.Arguments[0]!), (int)played.Arguments[1]!))
            .ToArray();

        Assert.That(
            played,
            Is.SupersetOf(
                from file in TheSampleScenesScenarioFiles
                from peers in PeerCountsTheGoalNames
                select (file, peers)));
    }

    /// <summary>
    /// Every scenario of the set as 2 and as 4 peers: the run passes, every checkpoint of it was compared
    /// peer by peer and none differed, every tick the file asks for ran, and every peer answered the file's
    /// claims the same way.
    /// </summary>
    [Category("Slow")]
    [TestCaseSource(nameof(EveryScenarioAsTwoAndFourPeers))]
    public void Run_WithAScenarioTheRepoShips_AsPeers_AgreesAtEveryCheckpoint(string scenario, int peers)
    {
        var exitCode = Run(
            ["run", scenario, "--peers", peers.ToString(CultureInfo.InvariantCulture), "--json"],
            CatalogFor(scenario),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(Ok), error);
        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(summary.GetProperty("peers").GetInt32(), Is.EqualTo(peers));
            Assert.That(summary.GetProperty("turnDelay").GetInt32(), Is.EqualTo(TheLongestTurnDelay));
            Assert.That(summary.GetProperty("checkpointsCompared").GetInt32(), Is.Positive);
            Assert.That(summary.GetProperty("checkpointsAgreed").GetBoolean(), Is.True);
            Assert.That(summary.GetProperty("mismatches").GetArrayLength(), Is.Zero);
            Assert.That(summary.GetProperty("ticksRun").GetInt64(), Is.EqualTo(summary.GetProperty("ticks").GetInt64()));
            Assert.That(ClaimsFailedPerPeer(summary), Has.Length.EqualTo(peers));
            Assert.That(ClaimsFailedPerPeer(summary), Is.All.Zero);
        });
    }

    // Every scenario file the repo ships, the engine's then the mod's, crossed with the peer counts the goal
    // names. Both folders are walked, so a file either side ships later is played here on its own.
    private static IEnumerable<TestCaseData> EveryScenarioAsTwoAndFourPeers() =>
        from scenario in TheScenariosTheEngineShips().Concat(ModScenarios.Files())
        from peers in PeerCountsTheGoalNames
        select new TestCaseData(scenario, peers)
            .SetArgDisplayNames(Path.GetFileNameWithoutExtension(scenario), peers + " peers");

    private static string[] TheScenariosTheEngineShips() =>
        [.. Directory.GetFiles(TheEnginesScenarioFolder, "*.json").Order(StringComparer.Ordinal)];

    // Whose modules the file names: the mod's own, for a file the mod ships, and the binary's otherwise. A
    // file whose folder moved falls to the engine's catalog, where the run refuses it by name.
    private static ModuleCatalog CatalogFor(string scenario) =>
        string.Equals(Path.GetDirectoryName(scenario), ModScenarios.Folder, StringComparison.Ordinal)
            ? ModScenarios.Catalog()
            : ModuleCatalog.OfTheEngine;

    // How many of the file's claims each peer answered wrongly, peer by peer: a peered run reports every
    // peer's own claims.
    private static int[] ClaimsFailedPerPeer(JsonElement summary) =>
        [.. summary.GetProperty("claims").EnumerateArray()
            .Select(peer => peer.GetProperty("claims").GetProperty("failed").GetInt32())];

    private int Run(string[] options, ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter(CultureInfo.InvariantCulture);
        using var problems = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = Program.Run(
            [.. options, "--runs", _runs.Path, "--threads", TwoThreads],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
