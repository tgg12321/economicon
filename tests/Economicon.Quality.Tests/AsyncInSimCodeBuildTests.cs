// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The determinism rules reach a real build through the shared settings, not only the in-memory compilations
/// of Economicon.Analyzers.Tests: a project that sets a tier gets them from quality/Economicon.props without
/// naming them, which is what a game or a mod does.
/// </summary>
[Category("Slow")]
public class AsyncInSimCodeBuildTests
{
    // Design section 5: simulation code is never async. Nothing else in this file breaks a rule.
    private const string Awaits = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Awaits, which a simulation assembly must not do.</summary>
        public static class Fixture
        {
            public static async Task<long> Settle(long amount)
            {
                await Task.Yield();
                return amount;
            }
        }

        """;

    private static readonly string[] OnlyTheAsyncRule = ["ECON0103"];

    [Test]
    public async Task Build_OfATierLProjectWithAnAsyncMethod_FailsWithOnlyECON0103NamingTheMethod()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", Awaits);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheAsyncRule), build.Output);
            Assert.That(build.Errors.Select(error => error.Message), Has.All.Contains("'Settle'"));
        });
    }

    [Test]
    public async Task Build_OfAProjectWithNoTierAndTheSameSource_Succeeds()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: null, Awaits);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Errors, Is.Empty);
        });
    }
}
