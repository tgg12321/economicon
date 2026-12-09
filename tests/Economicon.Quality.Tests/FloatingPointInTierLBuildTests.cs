// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// ECON0100 reaches a real build through the shared settings, and reaches tier L alone: design section 5
/// allows <c>float</c> and <c>double</c> in tier A, where the simulation is float-heavy on purpose, so the
/// tier a project sets is what decides whether the same source builds.
/// </summary>
[Category("Slow")]
public class FloatingPointInTierLBuildTests
{
    // A rate held as a double and multiplied, which tier L state and arithmetic must not be. Nothing else in
    // this file breaks a rule.
    private const string ADoubleRate = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Prices in floating point, which tier L must not.</summary>
        public sealed class Fixture
        {
            private readonly double _rate = 1;

            public long Charge(long amount) => (long)(amount * _rate);
        }

        """;

    private static readonly string[] OnlyTheFloatingPointRule = ["ECON0100"];

    [Test]
    public async Task Build_OfATierLProjectWithADoubleRate_FailsWithOnlyECON0100NamingTheField()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", ADoubleRate);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(
                build.Errors.Select(error => error.Code).Distinct(StringComparer.Ordinal),
                Is.EqualTo(OnlyTheFloatingPointRule),
                build.Output);
            Assert.That(build.Errors.Select(error => error.Message), Has.Some.Contains("The field '_rate'"));
        });
    }

    [Test]
    public async Task Build_OfATierAProjectWithTheSameSource_Succeeds()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "A", ADoubleRate);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Errors, Is.Empty);
        });
    }
}
