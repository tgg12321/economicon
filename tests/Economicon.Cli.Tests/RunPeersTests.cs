// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ run &lt;scenario&gt; --peers N</c>: the same scenario played as N peers of one game in
/// one process, with every checkpoint's state compared peer by peer (work/m2-multi-peer-checks/goal.md,
/// Done when 2). What these tests hold it to is the answer a reader and a tool get: the exit code, what is
/// said about the peers, and that a count no group could take is refused before anything runs.
/// </summary>
/// <remarks>
/// A test that starts peers is slow-tier, as every multi-peer run in this goal is (goal.md, Constraints);
/// the command line's own refusals start nothing and stay fast.
/// </remarks>
public class RunPeersTests
{
    private const int Ok = 0;
    private const int UsageError = 2;
    private const string TwoPeers = "2";
    private const string OneThread = "1";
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
    public void Run_WithAPeerCountThatIsNoNumber_PrintsTheUsage()
    {
        var exitCode = Run(["run", TheScenario("turn-order"), "--peers", "plenty"], out _, out var error);

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error, Does.StartWith("Usage: econ run"));
    }

    private static string TheScenario(string name) =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", name + ".json");

    private int Run(string[] options, out string output, out string error)
    {
        using var written = new StringWriter(CultureInfo.InvariantCulture);
        using var problems = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = Program.Run(
            [.. options, "--runs", _runs.Path, "--threads", OneThread], written, problems, new FakeClock(Now));
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
