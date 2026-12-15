// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>Readonly RNG storage must fail at build time before defensive copies can repeat draws.</summary>
public class ReadonlyRandomSourceAnalyzerTests
{
    [TestCase("L")]
    [TestCase("A")]
    [TestCase(null)]
    public void Over_ReadonlyFieldInAnyAssembly_IsAnError(string? tier)
    {
        const string source = """
            public class Dice
            {
                public readonly Economicon.Core.RandomSource Rng;
            }
            """;

        var reported = ReportedByRule.Over(new ReadonlyRandomSourceAnalyzer(), source, tier);

        Assert.That(reported.Single().Id, Is.EqualTo("ECON0106"));
        Assert.That(reported.Single().Severity, Is.EqualTo(DiagnosticSeverity.Error));
        Assert.That(reported.Single().GetMessage(), Is.EqualTo(
            "'Rng' holds RandomSource readonly: the struct would be copied and repeat its draws. "
            + "Hold it in a non-readonly field or pass it by ref."));
        Assert.That(
            reported.Single().Location.SourceTree!.GetText().ToString(reported.Single().Location.SourceSpan),
            Is.EqualTo("Rng"));
    }

    [TestCase("public static readonly Economicon.Core.RandomSource Rng;", "class")]
    [TestCase("public readonly Economicon.Core.RandomSource Rng;", "readonly struct")]
    [TestCase("public void Draw(in Economicon.Core.RandomSource rng) { }", "class")]
    [TestCase("public void Draw(ref readonly Economicon.Core.RandomSource rng) { }", "class")]
    [TestCase("public delegate void Draw(in Economicon.Core.RandomSource rng);", "class")]
    public void Over_ReadonlyDeclaration_IsReported(string member, string holder)
    {
        var source = $$"""
            public {{holder}} Dice
            {
                {{member}}
            }
            """;

        var reported = ReportedByRule.IdsOver(new ReadonlyRandomSourceAnalyzer(), source, tier: null);

        Assert.That(reported.Single(), Is.EqualTo("ECON0106"));
    }

    [TestCase("public Economicon.Core.RandomSource Rng;")]
    [TestCase("public void Draw(ref Economicon.Core.RandomSource rng) { }")]
    [TestCase("public void Draw(Economicon.Core.RandomSource rng) { }")]
    [TestCase("public readonly System.DateTime Time;")]
    [TestCase("public void Draw(in System.DateTime time) { }")]
    public void Over_MutableRngOrAnotherStruct_IsNotReported(string member)
    {
        var source = $$"""
            public class Dice
            {
                {{member}}
            }
            """;

        var reported = ReportedByRule.IdsOver(new ReadonlyRandomSourceAnalyzer(), source, tier: "L");

        Assert.That(reported, Is.Empty);
    }
}
