// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A build of a tier A project that takes one of the routes around System.Math stops, and names the member
/// and what to use instead. One family of routes per source; SimBannedSymbolsTests reads the whole list.
/// </summary>
[Category("Slow")]
public class SimBannedMathCallTests
{
    private const string CallsTheSystemSine = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Calls the system sine, which a simulation assembly must not do.</summary>
        public static class Fixture
        {
            public static double Sine(double angle) => double.Sin(angle);
        }

        """;

    private const string CallsTheFixedWidthVectorSine = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Runtime.Intrinsics;

        namespace Scratch;

        /// <summary>Calls the system sine a lane at a time, which a simulation assembly must not do.</summary>
        public static class Fixture
        {
            public static Vector128<double> Sine(Vector128<double> angles) => Vector128.Sin(angles);
        }

        """;

    private const string CallsTheCpuWidthVectorSine = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Numerics;

        namespace Scratch;

        /// <summary>Calls the system sine over a CPU-width vector, which a simulation assembly must not do.</summary>
        public static class Fixture
        {
            public static Vector<double> Sine(Vector<double> angles) => Vector.Sin(angles);
        }

        """;

    private const string CallsTheSystemRotation = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Numerics;

        namespace Scratch;

        /// <summary>Builds a rotation from system trigonometry, which a simulation assembly must not do.</summary>
        public static class Fixture
        {
            public static Quaternion Rotation(float yaw) => Quaternion.CreateFromYawPitchRoll(yaw, 0f, 0f);
        }

        """;

    private static readonly string[] OnlyTheBannedSymbolError = ["RS0030"];

    [Test]
    public async Task Build_OfATierAProjectCallingTheSystemSine_FailsNamingTheMemberAndFMath()
    {
        var build = await TierABuildOf(CallsTheSystemSine);

        AssertOnlyBannedSymbolErrors(build, "double.Sin", "Use FMath.Sin from Economicon.FloatMath");
    }

    [Test]
    public async Task Build_OfATierAProjectCallingTheFixedWidthVectorSine_FailsNamingTheMemberAndFMath()
    {
        var build = await TierABuildOf(CallsTheFixedWidthVectorSine);

        AssertOnlyBannedSymbolErrors(
            build, "Vector128.Sin", "Use FMath.Sin from Economicon.FloatMath on each lane");
    }

    [Test]
    public async Task Build_OfATierAProjectCallingTheCpuWidthVectorSine_FailsNamingTheMemberAndFMath()
    {
        var build = await TierABuildOf(CallsTheCpuWidthVectorSine);

        AssertOnlyBannedSymbolErrors(
            build, "Vector.Sin", "Use FMath.Sin from Economicon.FloatMath on each lane");
    }

    [Test]
    public async Task Build_OfATierAProjectBuildingARotation_FailsNamingTheMemberAndFMath()
    {
        var build = await TierABuildOf(CallsTheSystemRotation);

        AssertOnlyBannedSymbolErrors(
            build, "Quaternion.CreateFromYawPitchRoll", "use FMath.Sin and FMath.Cos");
    }

    [TestCaseSource(nameof(TheFamilies))]
    public async Task Build_OfAProjectWithNoTierAndTheSameSource_Succeeds(string source)
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: null, source);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Errors, Is.Empty);
        });
    }

    private static IEnumerable<TestCaseData> TheFamilies() =>
    [
        new TestCaseData(CallsTheSystemSine).SetArgDisplayNames("the system sine"),
        new TestCaseData(CallsTheFixedWidthVectorSine).SetArgDisplayNames("a fixed-width vector sine"),
        new TestCaseData(CallsTheCpuWidthVectorSine).SetArgDisplayNames("a CPU-width vector sine"),
        new TestCaseData(CallsTheSystemRotation).SetArgDisplayNames("a system rotation"),
    ];

    private static async Task<BuildResult> TierABuildOf(string source)
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "A", source);

        return await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);
    }

    private static void AssertOnlyBannedSymbolErrors(BuildResult build, string member, string replacement)
    {
        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(
                build.Errors.Select(error => error.Code).Distinct(StringComparer.Ordinal),
                Is.EqualTo(OnlyTheBannedSymbolError),
                build.Output);
            Assert.That(build.Errors.Select(error => error.Message), Has.Some.Contains(member), build.Output);
            Assert.That(
                build.Errors.Select(error => error.Message), Has.Some.Contains(replacement), build.Output);
        });
    }
}
