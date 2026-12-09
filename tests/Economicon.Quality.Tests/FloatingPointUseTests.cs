// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

public class FloatingPointUseTests
{
    private const string DeclaresADouble = """
        namespace Scratch;

        public static class Rate
        {
            public static double Share => 1;
        }
        """;

    // Floating point with none of its names in sight: the three ways a literal is one by its own shape, and
    // the hex and integer literals that look like one and are not. A grown array sized through a 2.0, as
    // here, is the plausible version - nothing in the line says "double" and the rounding is the CPU's.
    private const string MultipliesByAFloatingPointLiteral = """
        namespace Scratch;

        public static class Slots
        {
            public static long Grown(int slots) => (long)(slots * 2.0);

            public static long Scaled(int slots) => (long)(slots * 1e3);

            public static long Half(int slots) => (long)(slots * .5f);

            public static long Doubled(int slots) => slots * 2;

            public static ulong Mask => 0xFFFF_FFFFUL;

            public static ulong Stride => 0x9E37_79B9_7F4A_7C15UL;
        }
        """;

    private static readonly int[] TheThreeLiteralLines = [5, 7, 9];

    private const string TalksAboutFloatingPointInComments = """
        // A double carries 53 significant bits, so Math.Sqrt is not ours to call.
        /// <summary>Never a float, never a decimal.</summary>
        /* Math, double, float, decimal:
           all out. */
        public static long Steps => 1; // not a double either
        """;

    private const string TalksAboutFloatingPointInLiteralText = """
        public static char Quote => '"';
        public static string Name => "a double, a float, a decimal and Math";
        public static string Escaped => "a \" double \" between quotes";
        public static string Message(long steps) => $"a double of {steps} {{Math}}";
        """;

    private const string CallsMathInsideAnInterpolatedHole = """
        public static string Message(long steps) =>
            $"steps: {Math.Abs(steps).ToString("D10", CultureInfo.InvariantCulture)}";
        """;

    private const string HoldsAVerbatimStringLiteral = """
        public static string Folder => @"C:\economicon";
        """;

    private static readonly string[] TheDoubleOnLineFive = ["Rate.cs:5: public static double Share => 1;"];

    private static readonly int[] TheSecondLine = [2];

    [Test]
    public void In_ASourceThatDeclaresADouble_NamesTheFileTheLineAndTheCode()
    {
        var uses = FloatingPointUse.In("Rate.cs", DeclaresADouble);

        Assert.That(uses.Select(use => use.ToString()), Is.EqualTo(TheDoubleOnLineFive));
    }

    [Test]
    public void In_ASourceThatMultipliesByAFloatingPointLiteral_NamesOnlyTheLinesThatHoldOne()
    {
        var uses = FloatingPointUse.In("Slots.cs", MultipliesByAFloatingPointLiteral);

        Assert.That(uses.Select(use => use.Line), Is.EqualTo(TheThreeLiteralLines));
    }

    [Test]
    public void In_ASourceThatOnlyTalksAboutFloatingPointInComments_FindsNothing()
    {
        var uses = FloatingPointUse.In("Steps.cs", TalksAboutFloatingPointInComments);

        Assert.That(uses, Is.Empty);
    }

    [Test]
    public void In_ASourceThatOnlyTalksAboutFloatingPointInLiteralText_FindsNothing()
    {
        var uses = FloatingPointUse.In("Name.cs", TalksAboutFloatingPointInLiteralText);

        Assert.That(uses, Is.Empty);
    }

    [Test]
    public void In_ASourceThatCallsMathInsideAnInterpolatedStringsHole_NamesThatLine()
    {
        var uses = FloatingPointUse.In("Message.cs", CallsMathInsideAnInterpolatedHole);

        Assert.That(uses.Select(use => use.Line), Is.EqualTo(TheSecondLine));
    }

    [Test]
    public void In_ASourceHoldingAStringLiteralTheScanCannotRead_ThrowsNamingTheFileAndTheLine()
    {
        var unreadable = Assert.Throws<InvalidOperationException>(
            () => FloatingPointUse.In("Folder.cs", HoldsAVerbatimStringLiteral));

        Assert.That(unreadable?.Message, Does.StartWith("Folder.cs:1 holds a verbatim or raw string literal"));
    }
}
