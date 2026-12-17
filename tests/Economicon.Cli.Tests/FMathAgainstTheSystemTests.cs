// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.FloatMath;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Times the engine's functions beside the system's own over exactly the arguments the two
/// <c>decimal-math</c> scenarios call them with, so a reader of the scenarios' numbers knows what the same
/// work costs through <see cref="Math"/>. It is a comparison for context: the budgets are the scenarios' and
/// nothing here asserts anything about the system's numbers, which are the host runtime's and not ours to
/// hold to a figure.
/// </summary>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class FMathAgainstTheSystemTests
{
    // One scenario tick's worth of calls to a function, run several times so that a round the PC disturbed
    // does not become the number: the fastest round is the one least interrupted.
    private const int Calls = FMathDoubleLoad.CallsPerFunctionPerTick;
    private const int Rounds = 5;

    [Test]
    public void TheElevenDoubleFunctions_AreTimedBesideTheSystems_OverTheScenariosOwnArguments()
    {
        var arguments = new FMathDoubleArguments(Calls);
        var exponents = arguments.Exponents;
        var logarithmArguments = arguments.LogarithmArguments;
        var base10Arguments = arguments.Base10Arguments;
        var powerBases = arguments.PowerBases;
        var powerExponents = arguments.PowerExponents;
        var angles = arguments.Angles;
        var units = arguments.Units;
        var opposites = arguments.Opposites;
        var adjacents = arguments.Adjacents;

        var rows = new[]
        {
            Compare("exp", call => Bits(FMath.Exp(exponents[call])), call => Bits(Math.Exp(exponents[call]))),
            Compare(
                "log",
                call => Bits(FMath.Log(logarithmArguments[call])),
                call => Bits(Math.Log(logarithmArguments[call]))),
            Compare(
                "log10",
                call => Bits(FMath.Log10(base10Arguments[call])),
                call => Bits(Math.Log10(base10Arguments[call]))),
            Compare(
                "pow",
                call => Bits(FMath.Pow(powerBases[call], powerExponents[call])),
                call => Bits(Math.Pow(powerBases[call], powerExponents[call]))),
            Compare("sin", call => Bits(FMath.Sin(angles[call])), call => Bits(Math.Sin(angles[call]))),
            Compare("cos", call => Bits(FMath.Cos(angles[call])), call => Bits(Math.Cos(angles[call]))),
            Compare("tan", call => Bits(FMath.Tan(angles[call])), call => Bits(Math.Tan(angles[call]))),
            Compare("sincos", call => BitsOfBoth(FMath.SinCos(angles[call])), call => BitsOfBoth(Math.SinCos(angles[call]))),
            Compare("asin", call => Bits(FMath.Asin(units[call])), call => Bits(Math.Asin(units[call]))),
            Compare("acos", call => Bits(FMath.Acos(units[call])), call => Bits(Math.Acos(units[call]))),
            Compare(
                "atan2",
                call => Bits(FMath.Atan2(opposites[call], adjacents[call])),
                call => Bits(Math.Atan2(opposites[call], adjacents[call]))),
        };

        Report("double", rows);

        // Only ours are asserted: that every function was measured over calls that really ran. What the
        // system's functions cost is the host runtime's business.
        Assert.That(rows.Select(row => row.Name), Is.EqualTo(TheElevenDoubleFunctions));
        Assert.That(rows.Select(row => row.OursNanosecondsACall), Has.All.GreaterThan(0));
        Assert.That(rows.Select(row => row.OursFold), Has.All.Not.Zero);
    }

    [Test]
    public void TheSevenFloatFunctions_AreTimedBesideTheSystems_OverTheScenariosOwnArguments()
    {
        var arguments = new FMathFloatArguments(Calls);
        var exponents = arguments.Exponents;
        var logarithmArguments = arguments.LogarithmArguments;
        var base10Arguments = arguments.Base10Arguments;
        var powerBases = arguments.PowerBases;
        var powerExponents = arguments.PowerExponents;
        var angles = arguments.Angles;
        var units = arguments.Units;

        var rows = new[]
        {
            Compare("exp", call => Bits(FMath.Exp(exponents[call])), call => Bits(MathF.Exp(exponents[call]))),
            Compare(
                "log",
                call => Bits(FMath.Log(logarithmArguments[call])),
                call => Bits(MathF.Log(logarithmArguments[call]))),
            Compare(
                "log10",
                call => Bits(FMath.Log10(base10Arguments[call])),
                call => Bits(MathF.Log10(base10Arguments[call]))),
            Compare(
                "pow",
                call => Bits(FMath.Pow(powerBases[call], powerExponents[call])),
                call => Bits(MathF.Pow(powerBases[call], powerExponents[call]))),
            Compare("sin", call => Bits(FMath.Sin(angles[call])), call => Bits(MathF.Sin(angles[call]))),
            Compare("cos", call => Bits(FMath.Cos(angles[call])), call => Bits(MathF.Cos(angles[call]))),
            Compare("acos", call => Bits(FMath.Acos(units[call])), call => Bits(MathF.Acos(units[call]))),
        };

        Report("float", rows);

        Assert.That(rows.Select(row => row.Name), Is.EqualTo(TheSevenFloatFunctions));
        Assert.That(rows.Select(row => row.OursNanosecondsACall), Has.All.GreaterThan(0));
        Assert.That(rows.Select(row => row.OursFold), Has.All.Not.Zero);
    }

    private static readonly string[] TheElevenDoubleFunctions =
    [
        "exp", "log", "log10", "pow", "sin", "cos", "tan", "sincos", "asin", "acos", "atan2",
    ];

    private static readonly string[] TheSevenFloatFunctions =
    [
        "exp", "log", "log10", "pow", "sin", "cos", "acos",
    ];

    private static long Bits(double result) => BitConverter.DoubleToInt64Bits(result);

    private static long Bits(float result) => BitConverter.SingleToInt32Bits(result);

    private static long BitsOfBoth((double Sin, double Cos) result) =>
        unchecked(Bits(result.Sin) + Bits(result.Cos));

    /// <summary>
    /// Times a tick's worth of calls of each side over the same arguments. Both sides are called through a
    /// delegate, so the indirect call is in both numbers and the comparison is of the functions.
    /// </summary>
    private static Comparison Compare(string name, Func<int, long> ours, Func<int, long> theirs)
    {
        var (oursTime, oursFold) = Fastest(ours);
        var (theirsTime, theirsFold) = Fastest(theirs);
        return new Comparison(name, oursTime, oursFold, theirsTime, theirsFold);
    }

    private static (double NanosecondsACall, long Fold) Fastest(Func<int, long> function)
    {
        var fold = 0L;
        var fastest = long.MaxValue;
        for (var round = 0; round <= Rounds; round++)
        {
            fold = 0;
            var start = Stopwatch.GetTimestamp();
            for (var call = 0; call < Calls; call++)
            {
                fold = unchecked(fold + function(call));
            }

            var elapsed = Stopwatch.GetTimestamp() - start;

            // The first round pays for the delegate's first call and the methods behind it being compiled.
            if (round > 0)
            {
                fastest = Math.Min(fastest, elapsed);
            }
        }

        var nanoseconds = fastest * 1_000_000_000d / Stopwatch.Frequency / Calls;
        return (nanoseconds, fold);
    }

    private static void Report(string width, IReadOnlyList<Comparison> rows)
    {
        TestContext.Out.WriteLine(
            FormattableString.Invariant(
                $"{width}: nanoseconds a call over the scenario's own arguments, fastest of {Rounds} rounds of {Calls} calls."));
        TestContext.Out.WriteLine("function  ours    system  ours/system");
        foreach (var row in rows)
        {
            TestContext.Out.WriteLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{row.Name,-8}  {row.OursNanosecondsACall,6:F2}  {row.TheirsNanosecondsACall,6:F2}  {row.OursNanosecondsACall / row.TheirsNanosecondsACall,11:F2}"));
        }
    }

    private sealed record Comparison(
        string Name,
        double OursNanosecondsACall,
        long OursFold,
        double TheirsNanosecondsACall,
        long TheirsFold);
}
