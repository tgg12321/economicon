// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ run &lt;scenario&gt; --peers N</c>: the same scenario played as N peers of one game in
/// one process, with every checkpoint's state compared peer by peer (work/m2-multi-peer-checks/goal.md,
/// Done when 2). What these tests hold it to is the answer a reader and a tool get: the exit code, what is
/// said about the peers, and that a run no group could play is refused before anything runs.
/// </summary>
/// <remarks>
/// A test that starts peers is slow-tier, as every multi-peer run in this goal is (goal.md, Constraints);
/// the command line's own refusals start nothing and stay fast.
/// </remarks>
public class RunPeersTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;
    private const string TwoPeers = "2";
    private const string OneThread = "1";

    // A scenario of the one module a test hands in per peer, at the interval that compares every tick.
    private const string Drifting = """
        {
          "formatVersion": 2,
          "name": "test:peer-drift",
          "modules": [{ "id": "driftmod:mod", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    // A scenario of the module that throws on the second tick of the world of the seed it was built with.
    private const string Breaking = """
        {
          "formatVersion": 2,
          "name": "test:peer-break",
          "modules": [{ "id": "seedmod:mod", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    // The same scenario claiming a value of the store that no peer of it holds.
    private const string ClaimingWrongly = """
        {
          "formatVersion": 2,
          "name": "test:peer-drift",
          "modules": [{ "id": "driftmod:mod", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3,
          "settings": { "checkpointInterval": 1 },
          "assertions": [{ "select": "driftmod:number/0/0", "expected": 99 }]
        }
        """;

    // The same scenario claiming a store no world of it has, which one run refuses before a tick runs.
    private const string ClaimingNothing = """
        {
          "formatVersion": 2,
          "name": "test:peer-drift",
          "modules": [{ "id": "driftmod:mod", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3,
          "settings": { "checkpointInterval": 1 },
          "assertions": [{ "select": "driftmod:nothing/0/0", "expected": 1 }]
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void SetUp() => _runs = RunsFolder.Create();

    [TearDown]
    public void TearDown() => _runs.Dispose();

    [Category("Slow")]
    [Test]
    public void Run_WithTwoPeers_PlaysEveryTickOnBothAndExitsZero()
    {
        var exitCode = Run(["run", TheScenario("turn-order"), "--peers", TwoPeers], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain("as 2 peers"));
            Assert.That(output, Does.Contain("6 of 6 ticks"));
            Assert.That(output, Does.Contain("Pass."));
            Assert.That(output, Does.Contain("6 checkpoints"));
        });
    }

    [Category("Slow")]
    [Test]
    public void Run_WithTwoPeers_WritesNoRunFolder()
    {
        var exitCode = Run(["run", TheScenario("turn-order"), "--peers", TwoPeers], out _, out var error);

        Assert.That(exitCode, Is.EqualTo(Ok), error);
        Assert.That(_runs.Runs(), Is.Empty, "a peered run holds no run of its own to write");
    }

    [TestCase("0")]
    [TestCase("1")]
    [TestCase("9")]
    public void Run_WithAPeerCountNoGroupCouldTake_RefusesTheRun(string peers)
    {
        var exitCode = Run(["run", TheScenario("turn-order"), "--peers", peers], out _, out var error);

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error, Does.Contain("2 to 8").And.Contain(peers));
    }

    [Test]
    public void Run_WithPeersAndATrace_RefusesTheRun()
    {
        var exitCode = Run(
            ["run", TheScenario("turn-order"), "--peers", TwoPeers, "--trace"], out _, out var error);

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error, Does.Contain("--trace"));
    }

    [Category("Slow")]
    [Test]
    public void Run_WithPeersClaimingOtherModules_SaysWhichPeerAndStops()
    {
        using var scenarios = ScenarioFolder.Create();

        var exitCode = Run(
            ["run", scenarios.Write(Drifting), "--peers", TwoPeers],
            DriftingPeers(inTheVersion: true),
            out _,
            out var error);

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.That(error, Does.Contain("Peer 1").And.Contain("driftmod:mod"));
    }

    [Category("Slow")]
    [Test]
    public void Run_WithPeersWhoseClaimNamesStateNoWorldHas_RefusesTheRun()
    {
        using var scenarios = ScenarioFolder.Create();

        var exitCode = Run(
            ["run", scenarios.Write(ClaimingNothing), "--peers", TwoPeers],
            DriftingPeers(inTheVersion: false),
            out _,
            out var error);

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error, Does.Contain("driftmod:nothing"));
    }

    [Category("Slow")]
    [Test]
    public void Run_WithPeersWhoseStateParts_SaysTheTickPeerAndStoreAndExitsOne()
    {
        using var scenarios = ScenarioFolder.Create();

        var exitCode = Run(
            ["run", scenarios.Write(Drifting), "--peers", TwoPeers],
            DriftingPeers(inTheVersion: false),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("Fail."));
            Assert.That(output, Does.Contain("they do not agree"));
            Assert.That(output, Does.Contain("tick 0"));
            Assert.That(output, Does.Contain("peer 1"));
            Assert.That(output, Does.Contain("driftmod:number"));
        });
    }

    [Category("Slow")]
    [Test]
    public void Run_WithPeersWhoseClaimDidNotHold_SaysWhichPeerAndExitsOne()
    {
        using var scenarios = ScenarioFolder.Create();

        var exitCode = Run(
            ["run", scenarios.Write(ClaimingWrongly), "--peers", TwoPeers],
            AgreeingPeers(),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("Fail."));
            Assert.That(output, Does.Contain("they agree"));
            Assert.That(output, Does.Contain("of peer 0"));
            Assert.That(output, Does.Contain("of peer 1"));
            Assert.That(output, Does.Contain("driftmod:number/0/0"));
        });
    }

    [Category("Slow")]
    [Test]
    public void Run_WithPeersWhoseSystemThrew_NamesThePeerAndExitsThree()
    {
        using var scenarios = ScenarioFolder.Create();

        // Built to break on the seed the scenario names, so every peer's world throws on the same tick.
        var exitCode = Run(
            ["run", scenarios.Write(Breaking), "--peers", TwoPeers],
            new ModuleCatalog(() => new SeedWorldModule(breaksOnSeed: 7)),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(EngineError), error);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("Engine error on peer 0"));
            Assert.That(output, Does.Contain(SeedWorldModule.SystemId));
            Assert.That(output, Does.Contain(SeedWorldModule.Said));
        });
    }

    /// <summary>
    /// What <c>econ run --peers --json</c> says of a group whose peers agreed, field for field: the scenario,
    /// how many peers played it at what turn delay, how far they got, how many checkpoints were compared and
    /// that they agreed, and each peer's claims. It names no run folder and no time: a peered run writes
    /// none, so the same file played on two PCs prints the same line.
    /// </summary>
    [Category("Slow")]
    [Test]
    public void Run_WithPeersAndJson_SaysWhatTheGroupFoundFieldForField()
    {
        var exitCode = Run(
            ["run", TheScenario("turn-order"), "--peers", TwoPeers, "--json"], out var output, out var error);

        Assert.That(exitCode, Is.EqualTo(Ok), error);
        Golden.Verify(output, "RunPeersJson");
    }

    [Category("Slow")]
    [Test]
    public void Run_WithPeersWhoseStatePartsAndJson_HoldsTheMismatchsTickPeerAndStore()
    {
        using var scenarios = ScenarioFolder.Create();

        var exitCode = Run(
            ["run", scenarios.Write(Drifting), "--peers", TwoPeers, "--json"],
            DriftingPeers(inTheVersion: false),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("\"pass\":false"));
            Assert.That(output, Does.Contain("\"checkpointsAgreed\":false"));
            Assert.That(output, Does.Contain("\"tick\":0"));
            Assert.That(output, Does.Contain("\"peer\":1"));
            Assert.That(output, Does.Contain("\"store\":\"driftmod:number\""));
        });
    }

    [Category("Slow")]
    [Test]
    public void Run_WithPeersWhoseClaimDidNotHoldAndJson_HoldsEveryPeersClaims()
    {
        using var scenarios = ScenarioFolder.Create();

        var exitCode = Run(
            ["run", scenarios.Write(ClaimingWrongly), "--peers", TwoPeers, "--json"],
            AgreeingPeers(),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("\"peer\":0"));
            Assert.That(output, Does.Contain("\"peer\":1"));
            Assert.That(output, Does.Contain("\"failed\":1"));
            Assert.That(output, Does.Contain("driftmod:number/0/0"));
        });
    }

    /// <summary>
    /// What <c>econ run --peers --json</c> says of a start it refused: the fields of the refusal itself, so
    /// a tool reads which peer would have played another game and what of it differed, and not only the
    /// line a person reads on the error stream.
    /// </summary>
    [Category("Slow")]
    [Test]
    public void Run_WithPeersClaimingOtherModulesAndJson_HoldsTheRefusalsFields()
    {
        using var scenarios = ScenarioFolder.Create();

        var exitCode = Run(
            ["run", scenarios.Write(Drifting), "--peers", TwoPeers, "--json"],
            DriftingPeers(inTheVersion: true),
            out var output,
            out var error);

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.That(error, Does.Contain("Peer 1"));
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("\"pass\":false"));
            Assert.That(output, Does.Contain("\"peer\":1"));
            Assert.That(output, Does.Contain("driftmod:mod"));
        });
    }

    [Test]
    public void Run_WithAPeerCountThatIsNoNumber_PrintsTheUsage()
    {
        var exitCode = Run(["run", TheScenario("turn-order"), "--peers", "plenty"], out _, out var error);

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error, Does.StartWith("Usage: econ run"));
    }

    // One module per peer, each handed the number of the instance it is: the catalog builds one to read its
    // ID and version, and one more for every peer's world.
    private static ModuleCatalog DriftingPeers(bool inTheVersion)
    {
        var built = 0;
        return new ModuleCatalog(() => new PeerDriftModule(built++, inTheVersion));
    }

    // The same module in every peer, so their state agrees and only what the scenario claims of it is wrong.
    private static ModuleCatalog AgreeingPeers() => new(() => new PeerDriftModule(number: 0));

    private static string TheScenario(string name) =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", name + ".json");

    private int Run(string[] options, out string output, out string error) =>
        Run(options, ModuleCatalog.OfTheEngine, out output, out error);

    private int Run(string[] options, ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter(CultureInfo.InvariantCulture);
        using var problems = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = Program.Run(
            [.. options, "--runs", _runs.Path, "--threads", OneThread],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
