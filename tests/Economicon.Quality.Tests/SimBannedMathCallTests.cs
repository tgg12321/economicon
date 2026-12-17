// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A build of a tier A project that takes one of the routes around System.Math stops, and names the member
/// and what to use instead, while a build that calls the members the list keeps succeeds. A tier L project
/// cannot reach the float math library at all: holding what it returns is a double, which ECON0100 rejects.
/// One family of routes per source; SimBannedSymbolsTests reads the whole list.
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

    private const string CallsTheSineThroughGenericMath = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Numerics;

        namespace Scratch;

        /// <summary>Calls the system sine through generic math, which a simulation assembly must not do.</summary>
        public static class Fixture
        {
            public static T Sine<T>(T angle)
                where T : ITrigonometricFunctions<T> => T.Sin(angle);
        }

        """;

    private const string CallsTheHardwareFusedMultiplyAdd = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Runtime.Intrinsics;
        using System.Runtime.Intrinsics.X86;

        namespace Scratch;

        /// <summary>Multiplies and adds in one hardware step, which a simulation assembly must not do.</summary>
        public static class Fixture
        {
            public static double Fused(double a, double b, double c) =>
                Fma.MultiplyAdd(Vector128.CreateScalar(a), Vector128.CreateScalar(b), Vector128.CreateScalar(c))
                    .ToScalar();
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

    // Every member of double the ban list keeps (SimBannedSymbolsTests holds the list, and a test there
    // checks this source names each of them): a tier A project builds all of it.
    private const string CallsEveryKeptDoubleMember = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Globalization;

        namespace Scratch;

        /// <summary>Calls every member of double a simulation assembly may still call.</summary>
        public static class Fixture
        {
            public static double Shaped(double value) =>
                double.Sqrt(double.Abs(value)) + double.CopySign(value, -value) + double.Sign(value);

            public static double Bounded(double value, double low, double high) =>
                double.Clamp(value, low, high)
                + double.Min(value, low) + double.Max(value, high)
                + double.MinNumber(value, low) + double.MaxNumber(value, high)
                + double.MinMagnitude(value, low) + double.MaxMagnitude(value, high)
                + double.MinMagnitudeNumber(value, low) + double.MaxMagnitudeNumber(value, high);

            public static double Rounded(double value) =>
                double.Floor(value) + double.Ceiling(value) + double.Truncate(value) + double.Round(value)
                + double.Ieee754Remainder(value, 2.0);

            public static double Scaled(double value, int exponent) =>
                double.ScaleB(value, exponent) + double.ILogB(value)
                + double.BitIncrement(value) + double.BitDecrement(value);

            public static bool IsAValue(double value) =>
                double.IsFinite(value) || double.IsNaN(value) || double.IsInfinity(value)
                || double.IsPositiveInfinity(value) || double.IsNegativeInfinity(value);

            public static bool IsANumber(double value) =>
                double.IsNormal(value) || double.IsSubnormal(value) || double.IsRealNumber(value)
                || double.IsNegative(value) || double.IsPositive(value);

            public static bool IsAWholeNumber(double value) =>
                double.IsInteger(value) || double.IsEvenInteger(value) || double.IsOddInteger(value)
                || double.IsPow2(value);

            public static long Whole(double value) => double.ConvertToInteger<long>(value);

            public static double Widened(long value) =>
                double.CreateChecked(value) + double.CreateSaturating(value) + double.CreateTruncating(value);

            public static double Read(string text) =>
                double.TryParse(text, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : double.Parse(text, CultureInfo.InvariantCulture);
        }

        """;

    // The same members at the narrower width, which the list keeps at both.
    private const string CallsEveryKeptSingleMember = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Globalization;

        namespace Scratch;

        /// <summary>Calls every member of float a simulation assembly may still call.</summary>
        public static class Fixture
        {
            public static float Shaped(float value) =>
                float.Sqrt(float.Abs(value)) + float.CopySign(value, -value) + float.Sign(value);

            public static float Bounded(float value, float low, float high) =>
                float.Clamp(value, low, high)
                + float.Min(value, low) + float.Max(value, high)
                + float.MinNumber(value, low) + float.MaxNumber(value, high)
                + float.MinMagnitude(value, low) + float.MaxMagnitude(value, high)
                + float.MinMagnitudeNumber(value, low) + float.MaxMagnitudeNumber(value, high);

            public static float Rounded(float value) =>
                float.Floor(value) + float.Ceiling(value) + float.Truncate(value) + float.Round(value)
                + float.Ieee754Remainder(value, 2f);

            public static float Scaled(float value, int exponent) =>
                float.ScaleB(value, exponent) + float.ILogB(value)
                + float.BitIncrement(value) + float.BitDecrement(value);

            public static bool IsAValue(float value) =>
                float.IsFinite(value) || float.IsNaN(value) || float.IsInfinity(value)
                || float.IsPositiveInfinity(value) || float.IsNegativeInfinity(value);

            public static bool IsANumber(float value) =>
                float.IsNormal(value) || float.IsSubnormal(value) || float.IsRealNumber(value)
                || float.IsNegative(value) || float.IsPositive(value);

            public static bool IsAWholeNumber(float value) =>
                float.IsInteger(value) || float.IsEvenInteger(value) || float.IsOddInteger(value)
                || float.IsPow2(value);

            public static long Whole(float value) => float.ConvertToInteger<long>(value);

            public static float Widened(long value) =>
                float.CreateChecked(value) + float.CreateSaturating(value) + float.CreateTruncating(value);

            public static float Read(string text) =>
                float.TryParse(text, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : float.Parse(text, CultureInfo.InvariantCulture);
        }

        """;

    // Tier L calling the float math library: the call compiles, and what it gives back is the problem.
    private const string CallsTheFloatMathLibrary = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using Economicon.FloatMath;

        namespace Scratch;

        /// <summary>Calls the float math library from tier L, which must not hold what it returns.</summary>
        public static class Fixture
        {
            public static double Growth(double rate) => FMath.Exp(rate);
        }

        """;

    private static readonly string[] OnlyTheBannedSymbolError = ["RS0030"];

    private static readonly string[] OnlyTheFloatingPointRule = ["ECON0100"];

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
    public async Task Build_OfATierAProjectCallingTheSineThroughGenericMath_FailsNamingTheInterfaceAndFMath()
    {
        var build = await TierABuildOf(CallsTheSineThroughGenericMath);

        AssertOnlyBannedSymbolErrors(
            build, "ITrigonometricFunctions", "call FMath (Economicon.FloatMath) at the width you need");
    }

    [Test]
    public async Task Build_OfATierAProjectBuildingARotation_FailsNamingTheMemberAndFMath()
    {
        var build = await TierABuildOf(CallsTheSystemRotation);

        AssertOnlyBannedSymbolErrors(
            build, "Quaternion.CreateFromYawPitchRoll", "use FMath.Sin and FMath.Cos");
    }

    [Test]
    public async Task Build_OfATierAProjectFusingAMultiplyAndAddInHardware_FailsNamingTheNamespaceAndFMath()
    {
        var build = await TierABuildOf(CallsTheHardwareFusedMultiplyAdd);

        AssertOnlyBannedSymbolErrors(
            build, "System.Runtime.Intrinsics.X86", "FMath from Economicon.FloatMath");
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

    [TestCaseSource(nameof(TheKeptWidths))]
    public async Task Build_OfATierAProjectCallingEveryMemberTheListKeeps_Succeeds(string source)
    {
        var build = await TierABuildOf(source);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Errors, Is.Empty);
        });
    }

    [Test]
    public async Task Build_OfATierLProjectCallingTheFloatMathLibrary_FailsOnTheDoubleItWouldHold()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(
            folder, simTier: "L", CallsTheFloatMathLibrary, referencesFloatMath: true);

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
                Has.Some.Contains("The return type of 'Growth' is a double"),
                build.Output);
        });
    }

    private static IEnumerable<TestCaseData> TheKeptWidths() =>
    [
        new TestCaseData(CallsEveryKeptDoubleMember).SetArgDisplayNames("double"),
        new TestCaseData(CallsEveryKeptSingleMember).SetArgDisplayNames("float"),
    ];

    private static IEnumerable<TestCaseData> TheFamilies() =>
    [
        new TestCaseData(CallsTheSystemSine).SetArgDisplayNames("the system sine"),
        new TestCaseData(CallsTheFixedWidthVectorSine).SetArgDisplayNames("a fixed-width vector sine"),
        new TestCaseData(CallsTheCpuWidthVectorSine).SetArgDisplayNames("a CPU-width vector sine"),
        new TestCaseData(CallsTheSystemRotation).SetArgDisplayNames("a system rotation"),
        new TestCaseData(CallsTheSineThroughGenericMath).SetArgDisplayNames("generic math"),
        new TestCaseData(CallsTheHardwareFusedMultiplyAdd).SetArgDisplayNames("a hardware fused multiply-add"),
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
