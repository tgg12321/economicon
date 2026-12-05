// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

[Category("Slow")]
public class SimTierReferenceTests
{
    // Nothing in this file breaks a rule: only the project's references decide the outcome.
    private const string BreaksNoRule = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Breaks no rule, so the only error is the reference the project lacks.</summary>
        public static class Fixture
        {
            public static int Twice(int value) => value * 2;
        }

        """;

    // quality/Economicon.props reports the missing reference itself, before the compiler meets a tier stamp
    // it cannot resolve in a generated file.
    private static readonly string[] OnlyTheMissingReferenceError = ["ECON0001"];

    [Test]
    public async Task Build_OfATierLProjectThatDoesNotReferenceCore_FailsWithOnlyAnErrorNamingThePropertyAndCore()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", BreaksNoRule, referencesCore: false);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheMissingReferenceError), build.Output);
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.All.Contains("EconomiconSimTier").And.All.Contains("Economicon.Core"));
        });
    }

    // Only a tier needs the reference: quality/Economicon.props is shared with every game and mod, and most of
    // their projects have no tier and no use for Economicon.Core.
    [TestCase("L", true)]
    [TestCase(null, false)]
    public async Task Build_OfAProjectWithTheReferenceItsTierNeeds_Succeeds(string? simTier, bool referencesCore)
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier, BreaksNoRule, referencesCore);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Errors, Is.Empty);
        });
    }
}
