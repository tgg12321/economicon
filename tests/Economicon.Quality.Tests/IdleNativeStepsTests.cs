// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The headless game under the build games ship as (work/m7-release-build/goal.md, *Done when*, "Native
/// build checked"). The desktop download is JIT, because a C# mod needs it, so NativeAOT is only ever
/// checked here: a job that stopped playing the game, or that compared two reports a search found nothing
/// in, would leave the shipping build unchecked and green.
/// </summary>
public class IdleNativeStepsTests
{
    private const string Job = "native-aot";

    /// <summary>The headless game: econ, which carries the idle game's module.</summary>
    private const string TheHeadlessGame = "dotnet publish src/Economicon.Cli";

    /// <summary>The native binary the publish leaves, as the steps name it.</summary>
    private const string TheNativeBinary = "econ-aot/econ";

    /// <summary>The regular-runtime build of the same commit, as the steps name it.</summary>
    private const string TheRegularBuild = "src/Economicon.Cli/bin/Release/net10.0/econ.dll";

    /// <summary>
    /// The shipped scenarios the two builds are compared over: one straight run of the game with its data
    /// mod, and one that restarts it.
    /// </summary>
    private static readonly string[] TheIdleScenarios = ["idle-mod", "idle-restart"];

    // The whole point of the check: the game compiled ahead of time, with trimming and ahead-of-time
    // warnings failing the publish as every warning in this repository does. A publish that suppressed them
    // would ship a binary whose reflection the trimmer took away and say nothing.
    [Test]
    public void NativeAotJob_PublishesTheHeadlessGameAheadOfTime_SuppressingNoTrimOrAheadOfTimeWarning()
    {
        var publishing = CiWorkflow.StepsOfTheJob(Job)
            .Where(step => step.Contains(TheHeadlessGame, StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(publishing, Has.Length.EqualTo(1));
            Assert.That(publishing[0], Does.Contain("PublishAot=true"));
            Assert.That(publishing[0], Does.Not.Contain("SuppressTrimAnalysisWarnings"));
            Assert.That(publishing[0], Does.Not.Contain("SuppressAotAnalysisWarnings"));
            Assert.That(publishing[0], Does.Not.Contain("NoWarn"));
            Assert.That(publishing[0], Does.Not.Contain("warnaserror"));
        });
    }

    // Both builds of this commit play the same scenario file, so the comparison below is of two builds and
    // not of two runs of one.
    [Test]
    public void NativeAotJob_PlaysEveryIdleScenario_WithBothBuildsOfThisCommit()
    {
        var playing = PlayingStep();

        Assert.Multiple(() =>
        {
            Assert.That(playing, Does.Contain(TheNativeBinary));
            Assert.That(playing, Does.Contain(TheRegularBuild));
            foreach (var scenario in TheIdleScenarios)
            {
                Assert.That(playing, Does.Contain(scenario));
            }
        });
    }

    // The state hashes of each scenario, compared between the two builds: a difference is what a JIT-only
    // result, a trimmed-away path or a different ahead-of-time code generation looks like from outside.
    [Test]
    public void NativeAotJob_ComparesTheTwoBuildsStateHashes_ForEveryIdleScenarioItPlayed()
    {
        var comparing = ComparingStep();

        Assert.Multiple(() =>
        {
            Assert.That(comparing, Does.Contain("hashTrail"));
            Assert.That(comparing, Does.Contain("cmp "));
            foreach (var scenario in TheIdleScenarios)
            {
                Assert.That(comparing, Does.Contain(scenario));
            }
        });
    }

    // Each trail must have come out non-empty: two reports a search found no hash trail in are identical
    // files, so a comparison of them would pass while comparing nothing.
    [Test]
    public void NativeAotJob_RefusesAnIdleHashTrailThatCameOutEmpty()
    {
        Assert.That(ComparingStep(), Does.Contain("test -s"));
    }

    // One of the scenarios restarts the game: a restart clears and rebuilds the world's stores, which a
    // straight run never reaches (goal.md, *Done when*, "Native build checked").
    [Test]
    public void TheIdleScenariosCompared_IncludeOneThatRestartsTheGame()
    {
        var restarting = TheIdleScenarios
            .Select(scenario => Path.Combine(Worktree.Root, "scenarios", $"{scenario}.json"))
            .Where(path => File.ReadAllText(path).Contains("idle:restart", StringComparison.Ordinal));

        Assert.That(restarting, Is.Not.Empty);
    }

    // Played before compared: a comparison whose runs never happened reads folders that are not there.
    [Test]
    public void NativeAotJob_PlaysTheIdleScenarios_BeforeItComparesThem()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);

        Assert.That(
            Array.IndexOf(steps, ComparingStep()), Is.GreaterThan(Array.IndexOf(steps, PlayingStep())));
    }

    private static string PlayingStep() => TheOneStepRunning("run \"scenarios/$scenario.json\"");

    private static string ComparingStep() => TheOneStepRunning("$scenario-trail-jit.txt");

    private static string TheOneStepRunning(string what)
    {
        var steps = CiWorkflow.StepsOfTheJob(Job)
            .Where(step => step.Contains(what, StringComparison.Ordinal))
            .ToArray();

        Assert.That(steps, Has.Length.EqualTo(1), $"one step of the '{Job}' job running '{what}'");
        return steps[0];
    }
}
