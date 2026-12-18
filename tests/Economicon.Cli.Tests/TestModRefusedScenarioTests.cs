// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The scenario files the mod ships to be refused (goal.md, Risks: expected refusals): each one declares the
/// exit code the run must leave and what the refusal must name, and is played solo and as peers against that
/// declaration. They live in a folder of their own, which the sweeps of the scenarios that must pass never
/// read, so a file written to fail can never be counted as a passing multi-peer sample; and a file added to
/// that folder without a declared outcome fails the guard below rather than going unplayed.
/// </summary>
public class TestModRefusedScenarioTests
{
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;

    // The mod's refused files split no work, so each run is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    // The peer counts the goal names, which a refusal must be reached at as surely as solo.
    private static readonly int[] PeerCountsTheGoalNames = [2, 4];

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheFolder() => _runs.Dispose();

    /// <summary>
    /// What each file the mod expects refused must do: the file, the code the run leaves the shell, and the
    /// words the refusal must name. A claim of the mod's own store that does not hold fails the run and
    /// names the claim with both values; a module no catalog holds is refused before a tick runs, naming
    /// the module and the version the file asked for.
    /// </summary>
    private static TestCaseData[] TheOutcomesTheModDeclares() =>
    [
        Declared("claim-that-does-not-hold.json", ScenarioFailed, "testmod:stock/0/0", "expected 5, was 4"),
        Declared("module-no-catalog-holds.json", UsageError, "testmod:cold-store", "1.0.0"),
    ];

    [TestCaseSource(nameof(TheOutcomesTheModDeclares))]
    public void Run_WithAScenarioTheModExpectsRefused_ExitsOnTheCodeItDeclares_AndNamesWhy(
        string file, int declared, string[] named)
    {
        var exitCode = RunTheFile([Path.Combine(ModScenarios.RefusedFolder, file)], out var said);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(declared), said);
            Assert.That(said, Does.Contain(named[0]).And.Contain(named[1]));
        });
    }

    /// <summary>
    /// The same files as 2 and as 4 peers: a refusal is a refusal however many peers played it, so none of
    /// them can be read as a run that passed.
    /// </summary>
    [TestCaseSource(nameof(TheOutcomesTheModDeclaresAtEveryPeerCount))]
    public void Run_WithAScenarioTheModExpectsRefused_AsPeers_ReachesTheSameRefusal(
        string file, int declared, string[] named, int peers)
    {
        var exitCode = RunTheFile(
            [
                Path.Combine(ModScenarios.RefusedFolder, file),
                "--peers",
                peers.ToString(CultureInfo.InvariantCulture),
            ],
            out var said);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(declared), said);
            Assert.That(said, Does.Contain(named[0]).And.Contain(named[1]));
        });
    }

    /// <summary>
    /// The guard on the two folders: the mod ships files of both kinds, every file it expects refused has a
    /// declared outcome above, and no file is in both folders. The bug this catches is a failing file added
    /// beside the passing ones, where the sweep that expects every scenario to pass would either fail for it
    /// or, worse, count it as a peered run that agreed.
    /// </summary>
    [Test]
    public void TheFilesTheModExpectsRefused_EachHaveADeclaredOutcome_AndAreNoneOfTheFilesThatMustPass()
    {
        var refused = ModScenarios.RefusedFiles().Select(Path.GetFileName).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Not.Empty);
            Assert.That(ModScenarios.Files(), Is.Not.Empty);
            Assert.That(refused, Is.EquivalentTo(TheOutcomesTheModDeclares().Select(outcome => outcome.Arguments[0])));
            Assert.That(
                ModScenarios.Files().Select(Path.GetFileName),
                Has.No.AnyOf(refused),
                "a file the mod expects refused must not sit among the files that must pass");
        });
    }

    private static TestCaseData Declared(string file, int exitCode, string named, string alsoNamed) =>
        new TestCaseData(file, exitCode, new[] { named, alsoNamed }).SetArgDisplayNames(file);

    private static IEnumerable<TestCaseData> TheOutcomesTheModDeclaresAtEveryPeerCount() =>
        from outcome in TheOutcomesTheModDeclares()
        from peers in PeerCountsTheGoalNames
        select new TestCaseData([.. outcome.Arguments, peers])
            .SetArgDisplayNames((string)outcome.Arguments[0]!, peers + " peers");

    private int RunTheFile(string[] args, out string said)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", .. args, "--runs", _runs.Path, "--threads", OneThread],
            written,
            problems,
            new FakeClock(Now),
            ModScenarios.Catalog());
        said = written + problems.ToString();
        return exitCode;
    }
}
