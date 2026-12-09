// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// The log generator (design section 9): what it writes from an attributed partial method, and what it
/// refuses. A refusal is a build error, so a declaration it cannot write never compiles into something that
/// logs the wrong thing.
/// </summary>
public class LogMessageGeneratorTests
{
    private const string WithValues = """
        using Economicon.Core;
        using Microsoft.Extensions.Logging;

        namespace Workshop;

        internal static partial class Log
        {
            [LogMessage(LogLevel.Information, "Built {Count} widgets for {Owner}")]
            internal static partial void WidgetsBuilt(JsonLinesLogger logger, long count, string owner);
        }
        """;

    private const string WithoutValues = """
        using Economicon.Core;
        using Microsoft.Extensions.Logging;

        namespace Workshop;

        internal static partial class Log
        {
            [LogMessage(LogLevel.Warning, "The workshop is idle")]
            internal static partial void WorkshopIdle(JsonLinesLogger logger);
        }
        """;

    [Test]
    public void Generate_AnAttributedMethodWithValues_WritesAnImplementationThatCompiles()
    {
        var run = GeneratedByLogMessages.Over(WithValues);

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
        Assert.That(run.Written, Has.One.Items);
    }

    [Test]
    public void Generate_AnAttributedMethodWithoutValues_WritesAnImplementationThatCompiles()
    {
        var run = GeneratedByLogMessages.Over(WithoutValues);

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
        Assert.That(run.Written, Has.One.Items);
    }

    // Two methods on one type share a file, so two methods of the same name cannot collide over a file name.
    [Test]
    public void Generate_TwoOverloadsOfOneName_WritesBothIntoOneFile()
    {
        const string Overloads = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            namespace Workshop;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Built {Count} widgets")]
                internal static partial void WidgetsBuilt(JsonLinesLogger logger, long count);

                [LogMessage(LogLevel.Information, "Built {Count} widgets for {Owner}")]
                internal static partial void WidgetsBuilt(JsonLinesLogger logger, long count, string owner);
            }
            """;

        var run = GeneratedByLogMessages.Over(Overloads);

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
        Assert.That(run.Written, Has.One.Items);
    }

    [Test]
    public void Generate_AMethodInsideAnotherType_WritesAnImplementationThatCompiles()
    {
        const string Nested = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            namespace Workshop;

            internal partial struct Bench
            {
                internal static partial class Log
                {
                    [LogMessage(LogLevel.Error, "The bench broke")]
                    internal static partial void BenchBroke(JsonLinesLogger logger);
                }
            }
            """;

        var run = GeneratedByLogMessages.Over(Nested);

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
    }

    [Test]
    public void Generate_AMethodTwoPartialTypesDeep_WritesAnImplementationThatCompiles()
    {
        const string Deeper = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            namespace Workshop;

            internal partial class Floor
            {
                internal partial struct Bench
                {
                    internal static partial class Log
                    {
                        [LogMessage(LogLevel.Error, "The bench broke")]
                        internal static partial void BenchBroke(JsonLinesLogger logger);
                    }
                }
            }
            """;

        var run = GeneratedByLogMessages.Over(Deeper);

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
    }

    [Test]
    public void Generate_AMethodInNoNamespace_WritesAnImplementationThatCompiles()
    {
        const string Global = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Debug, "Nothing to do")]
                internal static partial void NothingToDo(JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(Global);

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
    }

    [Test]
    public void Generate_NoAttributedMethod_WritesNothing()
    {
        var run = GeneratedByLogMessages.Over("internal sealed class Nothing;");

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Written, Is.Empty);
    }

    // The source a tool writes is held to the six determinism rules too (each rule's
    // ConfigureGeneratedCodeAnalysis), so what the generator writes into a tier L assembly must be clean
    // under them or every project that declares a log method fails its own build.
    [Test]
    public void Generate_WhatItWritesInATierLAssembly_BreaksNoneOfTheSixDeterminismRules()
    {
        var run = GeneratedByLogMessages.Over(WithValues, tier: "L");

        Assert.That(run.Errors, Is.Empty);
        Assert.That(ReportedOverGrown(run), Is.Empty);
    }

    private static string[] ReportedOverGrown(GeneratedByLogMessages.Run run) =>
        [.. ReportedByRule.Over(EveryDeterminismRule.Instances, run.Grown).Select(found => found.ToString())];
}
