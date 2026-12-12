// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

public class NoFloatingPointInFixedMathTests
{
    // Fixed64's two conversions out are the only places floating point is allowed in these sources
    // (work/m1-fixed-math/goal.md, "No floating point inside"): the double one for a label, a chart or a log
    // line, and the float one for the published rows a frame draws from (work/m4-publication/progress.md,
    // T2). The analyzers that will ban the rest in tier L are a later goal, so until then this test is the
    // ban.
    private static readonly string[] OnlyTheConversionsOut =
    [
        "src/Economicon.Core/Fixed64.Display.cs: "
            + "public static explicit operator double(Fixed64 value) => value.Raw / (double)RawOne;",
        "src/Economicon.Core/Fixed64.Display.cs: "
            + "public static explicit operator float(Fixed64 value) => value.Raw / (float)RawOne;",
    ];

    private static readonly string[] TheTwoTypesAndTheMoneyHelpers = ["Fixed64.cs", "DMath.cs", "DMath.Money.cs"];

    [Test]
    public void FixedMathSources_NameFloatingPointOnlyWhereFixed64ConvertsOut()
    {
        var uses = FixedMathSources.FloatingPointUses();

        Assert.That(
            uses.Select(use => $"{use.File}: {use.Code}"),
            Is.EqualTo(OnlyTheConversionsOut),
            $"Floating point in Fixed64, DMath or the money helpers:{Environment.NewLine}{string.Join(Environment.NewLine, uses)}");
    }

    [Test]
    public void FixedMathSources_HoldTheFilesOfBothTypesAndOfTheMoneyHelpers()
    {
        Assert.That(FixedMathSources.Paths.Select(Path.GetFileName), Is.SupersetOf(TheTwoTypesAndTheMoneyHelpers));
    }
}
