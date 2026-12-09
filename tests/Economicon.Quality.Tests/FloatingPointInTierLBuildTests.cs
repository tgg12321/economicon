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

    // Floating point held inside another type, which this source never names: Vector3 carries three floats
    // in fields a real build can read, and Complex hides its two doubles behind a placeholder in the
    // reference assemblies a real build compiles against, so only a real build tells the two apart.
    private const string FloatingPointHeldInsideAnotherType = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Numerics;

        namespace Scratch;

        /// <summary>A course held in floating point, which tier L must not.</summary>
        public sealed class Fixture
        {
            private readonly Vector3 _from = Vector3.One;
            private readonly Complex _turn = Complex.One;

            public Vector3 Heading() => this._from + this._from;

            public Complex Turn() => this._turn;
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
    public async Task Build_OfATierLProjectHoldingFloatingPointInsideAnotherType_FailsWithOnlyECON0100()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", FloatingPointHeldInsideAnotherType);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(
                build.Errors.Select(error => error.Code).Distinct(StringComparer.Ordinal),
                Is.EqualTo(OnlyTheFloatingPointRule),
                build.Output);
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.Some.Contains("is a Vector3, which holds floating point"),
                build.Output);
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.Some.Contains("is a Complex, which holds floating point"),
                build.Output);
        });
    }

    [Test]
    public async Task Build_OfATierAProjectHoldingFloatingPointInsideAnotherType_Succeeds()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "A", FloatingPointHeldInsideAnotherType);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Errors, Is.Empty);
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
