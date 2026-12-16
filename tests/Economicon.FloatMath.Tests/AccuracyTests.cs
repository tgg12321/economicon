// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// What the library answers, measured against the reference over the whole range each function takes. One
/// last place is the bar: the result is either the nearest double to the true value or its neighbour, so no
/// caller can see a step that is not there.
/// </summary>
public class AccuracyTests
{
    /// <summary>
    /// Enough arguments for a sweep to meet every shape many times while staying inside the fast tier's
    /// second. The slow sweep is the one that covers the range.
    /// </summary>
    private const int Sample = 1_000;

    private const int Sweep = 100_000;

    [Test]
    public void Exp_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Exp", Sample, Arguments.ForExponential, FMath.Exp, AccuracyReference.Exp);

    [Test]
    public void Log_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log", Sample, Arguments.ForLogarithm, FMath.Log, AccuracyReference.Log);

    [Test]
    public void Log10_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log10", Sample, Arguments.ForLogarithm, FMath.Log10, AccuracyReference.Log10);

    [Test]
    [Category("Slow")]
    public void Exp_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Exp", Sweep, Arguments.ForExponential, FMath.Exp, AccuracyReference.Exp);

    [Test]
    [Category("Slow")]
    public void Log_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log", Sweep, Arguments.ForLogarithm, FMath.Log, AccuracyReference.Log);

    [Test]
    [Category("Slow")]
    public void Log10_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log10", Sweep, Arguments.ForLogarithm, FMath.Log10, AccuracyReference.Log10);

    /// <summary>
    /// Puts <paramref name="count"/> arguments through <paramref name="computed"/> and
    /// <paramref name="reference"/> and reports the widest gap and the argument that caused it, so a change
    /// that erodes the accuracy without crossing the bar still shows in the run's output.
    /// </summary>
    private static void AssertWithinOneLastPlace(
        string name,
        int count,
        Func<long, double> argumentAt,
        Func<double, double> computed,
        Func<double, Real> reference)
    {
        var worst = 0.0;
        var worstArgument = 0.0;
        for (var counter = 0L; counter < count; counter++)
        {
            var argument = argumentAt(counter);
            var error = AccuracyReference.ErrorInUlps(computed(argument), reference(argument)).Abs().ToDouble();
            if (error > worst)
            {
                worst = error;
                worstArgument = argument;
            }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{name}: worst error {worst:G4} last places over {count} arguments, at {worstArgument:R}"));
        Assert.That(worst, Is.LessThanOrEqualTo(1.0));
    }
}
