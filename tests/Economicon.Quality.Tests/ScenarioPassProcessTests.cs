// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// One scenario asked of a real child econ: that the child is really started, as the launch says, and that
/// what it printed on both streams really comes back. What a report's every field makes of the round trip is
/// read without a process in <c>ScenarioPassTests</c>.
/// </summary>
[Category("Slow")]
public class ScenarioPassProcessTests
{
    /// <summary>A run that refuses a command line takes about 0.1 s; half a minute means something is stuck.</summary>
    private static readonly TimeSpan PassTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // econ.dll is beside these tests because the project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration. A child of it is started the way a run started through
    // the dotnet on the path starts one: that dotnet, pointed at the assembly.
    private static readonly EconLaunch TheBuild =
        new("dotnet", [Path.Combine(AppContext.BaseDirectory, "econ.dll")]);

    /// <summary>
    /// A scenario of the suite's own code cannot be measured in a Debug build, so the child this drives is
    /// asked for a scenario no suite has: it refuses the command line before it reads its host, which is the
    /// one answer a child of any build gives. What the child said is what the parent has to carry, and the
    /// whole of it comes back in the one failure the scenario is left with.
    /// </summary>
    [Test]
    public void Report_AChildAskedForAScenarioNoSuiteHas_IsOneFailedScenarioCarryingWhatTheChildPrinted()
    {
        var pass = new ScenarioPass(TheBuild, "engine", "engine:no-such-scenario-6f2a1c", PassTimeout);

        var report = pass.Report();

        Assert.That(report.Scenario, Is.EqualTo("engine:no-such-scenario-6f2a1c"));
        Assert.That(report.Passes, Is.False);
        Assert.That(report.Failures, Has.Count.EqualTo(1));
        Assert.That(
            report.Failures[0],
            Does.Contain("it exited 2")
                .And.Contain("Unknown scenario 'engine:no-such-scenario-6f2a1c'")
                .And.Contain("bench engine --json --only engine:no-such-scenario-6f2a1c"));
    }

    /// <summary>
    /// A child that does not come back is stopped at the limit its pass was given and is one failed scenario
    /// saying so, rather than a pass waiting for good or an exception out of the middle of the suite
    /// (goal.md, <c>Done when</c>, item 3). The limit here is a millisecond, which no runtime starts in, so
    /// what is read is that the pass gives up loudly and says which command line it gave up on.
    /// </summary>
    [Test]
    public void Report_AChildThatOutstaysItsLimit_IsOneFailedScenarioSayingItWasStopped()
    {
        var pass = new ScenarioPass(TheBuild, "engine", "engine:core-load", TimeSpan.FromMilliseconds(1));

        var report = pass.Report();

        Assert.That(report.Scenario, Is.EqualTo("engine:core-load"));
        Assert.That(report.Passes, Is.False);
        Assert.That(report.Failures, Has.Count.EqualTo(1));
        Assert.That(
            report.Failures[0],
            Does.Contain("did not finish within")
                .And.Contain("was stopped")
                .And.Contain("bench engine --json --only engine:core-load"));
    }
}
