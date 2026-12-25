// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the check job must keep saying about the pictures a served world draws
/// (work/m4-control-screenshots/goal.md, *Done when*: the mod's own view and the served rendering and
/// refusal cases proven on three systems). Those cases need a GPU device, and macOS makes one only on a
/// program's main thread, where no test runs: its gate is given a filter that leaves the project out
/// (GateSolutionTests), so the job runs the cases as a program instead, as it does the host's. A step that
/// stopped running, or ran on some machines only, would leave a system where a served world cannot draw
/// green and unseen.
/// </summary>
public class ServedPictureStepsTests
{
    private const string Program = "tests/Economicon.Cli.Rendering.Tests";

    // Set on the machines whose reference pictures are committed. These cases run everywhere instead: a
    // served world draws on every system the gate runs, references or none.
    private const string OnlyWhereReferencesLive = "matrix.captures";

    [Test]
    public void CheckJob_DrawsTheServedPicturesAsAProgram_OnEveryMachineItChecks()
    {
        var step = ServedPictureStep();

        Assert.Multiple(() =>
        {
            Assert.That(step, Does.Contain("dotnet run --project"), "a program, not a test host");
            Assert.That(step, Does.Contain("-c Release"));
            Assert.That(step, Does.Not.Contain(OnlyWhereReferencesLive), "every machine, not only those");
            Assert.That(step, Does.Not.Contain("matrix.os =="), "every machine, none named by hand");
        });
    }

    // The step is the program's exit code or it is nothing: a run ending in a pipe reports the last
    // command's code, so a system where a served world cannot draw would leave the step green.
    [Test]
    public void CheckJob_PipesNothingOutOfTheServedPictures()
    {
        Assert.That(ServedPictureStep(), Does.Not.Contain('|'));
    }

    private static string ServedPictureStep()
    {
        string[] running =
        [
            .. CiWorkflow.StepsOfTheJob("check")
                .Where(step => step.Contains(Program, StringComparison.Ordinal)),
        ];

        Assert.That(running, Has.Length.EqualTo(1), "one step running the served picture cases as a program");
        return running[0];
    }
}
