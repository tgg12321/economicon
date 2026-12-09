// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// What the log generator refuses rather than writing something that logs the wrong thing: a value a log line
/// cannot hold (ECON0110), a declaration it cannot write (ECON0111), and a template that does not match its
/// values (ECON0112). Each refusal is a build error, so none of them can pass unnoticed.
/// </summary>
public class LogMessageRefusalTests
{
    [Test]
    public void Generate_AValueOfATypeALogLineCannotHold_NamesThatParameterAndItsType()
    {
        var run = GeneratedByLogMessages.Over(Declaring("double rate", "The rate is {Rate}"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0110"));
        Assert.That(run.Messages, Does.Contain("'rate'").And.Contain("double"));
    }

    [TestCase("bool whole", "Whole: {Whole}", TestName = "Generate_ABoolValue_IsRefused")]
    [TestCase("ulong count", "Count: {Count}", TestName = "Generate_AnUnsignedLongValue_IsRefused")]
    [TestCase("decimal price", "Price: {Price}", TestName = "Generate_ADecimalValue_IsRefused")]
    [TestCase("object thing", "Thing: {Thing}", TestName = "Generate_AnObjectValue_IsRefused")]
    [TestCase("long? count", "Count: {Count}", TestName = "Generate_ANullableLongValue_IsRefused")]
    [TestCase("System.DateTime at", "At: {At}", TestName = "Generate_ADateTimeValue_IsRefused")]
    public void Generate_AValueTheTypedCallCannotWrite_IsRefused(string parameter, string template)
    {
        var run = GeneratedByLogMessages.Over(Declaring(parameter, template));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0110"));
    }

    [TestCase("long count", "Count: {Count}", TestName = "Generate_ALongValue_IsWritten")]
    [TestCase("int count", "Count: {Count}", TestName = "Generate_AnIntValue_IsWritten")]
    [TestCase("string owner", "Owner: {Owner}", TestName = "Generate_AStringValue_IsWritten")]
    [TestCase("string? owner", "Owner: {Owner}", TestName = "Generate_ANullableStringValue_IsWritten")]
    public void Generate_AValueTheTypedCallWrites_IsWritten(string parameter, string template)
    {
        var run = GeneratedByLogMessages.Over(Declaring(parameter, template));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
    }

    [Test]
    public void Generate_EveryBadValueOfOneMethod_IsReportedRatherThanOnlyTheFirst()
    {
        var run = GeneratedByLogMessages.Over(Declaring("double rate, bool whole", "{Rate} {Whole}"));

        Assert.That(run.Reported, Has.Exactly(2).Items.EqualTo("ECON0110"));
    }

    [Test]
    public void Generate_AMethodThatIsNotStatic_SaysSo()
    {
        const string Instance = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal partial class Log
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal partial void Idle(JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(Instance);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("it is not static"));
    }

    [Test]
    public void Generate_AMethodThatIsNotPartial_SaysSo()
    {
        const string NotPartial = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static class Log
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal static void Idle(JsonLinesLogger logger)
                {
                }
            }
            """;

        var run = GeneratedByLogMessages.Over(NotPartial);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("it is not partial"));
    }

    [Test]
    public void Generate_APartialMethodSomethingElseAlreadyImplements_SaysSo()
    {
        const string Implemented = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal static partial void Idle(JsonLinesLogger logger);

                internal static partial void Idle(JsonLinesLogger logger)
                {
                }
            }
            """;

        var run = GeneratedByLogMessages.Over(Implemented);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
    }

    [Test]
    public void Generate_AMethodThatDoesNotReturnVoid_SaysSo()
    {
        const string Returns = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal static partial long Idle(JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(Returns);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("it does not return void"));
    }

    [Test]
    public void Generate_AMethodWithNoLoggerAtAll_SaysSo()
    {
        const string NoLogger = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal static partial void Idle();
            }
            """;

        var run = GeneratedByLogMessages.Over(NoLogger);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("JsonLinesLogger"));
    }

    [Test]
    public void Generate_AMethodWhoseFirstParameterIsNotTheLogger_SaysSo()
    {
        const string WrongFirst = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Built {Count}")]
                internal static partial void Built(long count, JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(WrongFirst);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("its first parameter is not a"));
    }

    [Test]
    public void Generate_AValuePassedByReference_SaysSo()
    {
        const string ByReference = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Built {Count}")]
                internal static partial void Built(JsonLinesLogger logger, ref long count);
            }
            """;

        var run = GeneratedByLogMessages.Over(ByReference);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
    }

    [Test]
    public void Generate_AGenericMethod_SaysSo()
    {
        const string Generic = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal static partial void Idle<TValue>(JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(Generic);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("generic"));
    }

    [Test]
    public void Generate_AMethodOnAGenericType_SaysSo()
    {
        const string GenericType = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log<TValue>
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal static partial void Idle(JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(GenericType);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("generic"));
    }

    // Only the type that immediately holds a partial method has to be partial, so this source compiles on its
    // own. The generated part repeats every enclosing declaration, and a repeated non-partial one is a second
    // declaration of that type: CS0101 at a file the author never wrote, instead of a word about the log method.
    [TestCase(OneLevel, TestName = "Generate_AnEnclosingTypeThatIsNotPartial_SaysSo")]
    [TestCase(TwoLevels, TestName = "Generate_AnEnclosingTypeDeeperUpThatIsNotPartial_SaysSo")]
    public void Generate_AnEnclosingTypeThatIsNotPartial_IsRefusedByName(string source)
    {
        var run = GeneratedByLogMessages.Over(source);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("the type 'Bench' around it is not partial"));
        Assert.That(run.Messages, Does.Contain("mark every type around a log method partial"));
        Assert.That(run.Written, Is.Empty);
        Assert.That(run.Errors.Where(error => error.Contains("CS0101")), Is.Empty);
    }

    private const string OneLevel = """
        using Economicon.Core;
        using Microsoft.Extensions.Logging;

        internal struct Bench
        {
            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal static partial void Idle(JsonLinesLogger logger);
            }
        }
        """;

    private const string TwoLevels = """
        using Economicon.Core;
        using Microsoft.Extensions.Logging;

        internal partial class Workshop
        {
            internal struct Bench
            {
                internal static partial class Log
                {
                    [LogMessage(LogLevel.Information, "Idle")]
                    internal static partial void Idle(JsonLinesLogger logger);
                }
            }
        }
        """;

    // LogLevel.None means "write nothing", so a log method declared at it could never write a line.
    [Test]
    public void Generate_ALevelNoLineIsWrittenAt_SaysSo()
    {
        const string NoLevel = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.None, "Idle")]
                internal static partial void Idle(JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(NoLevel);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("which writes nothing"));
    }

    [Test]
    public void Generate_ALevelThatIsNotOneOfTheLevels_SaysSo()
    {
        const string Nonsense = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage((LogLevel)99, "Idle")]
                internal static partial void Idle(JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(Nonsense);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
    }

    [TestCase("Built {Count} of {Owner}", TestName = "Generate_MoreHolesThanValues_IsRefused")]
    [TestCase("Built", TestName = "Generate_FewerHolesThanValues_IsRefused")]
    public void Generate_ATemplateWhoseHolesDoNotMatchItsValues_SaysSo(string template)
    {
        var run = GeneratedByLogMessages.Over(Declaring("long count", template));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0112"));
    }

    // The typed call refuses a template with anything but text and {Name} holes (LogTemplate), and it refuses
    // it by throwing while a tick runs. The generator refuses the same templates at build time instead.
    [TestCase("Built {{Count}} widgets", TestName = "Generate_AnEscapedBrace_IsRefused")]
    [TestCase("Built {Count:n0} widgets", TestName = "Generate_AHoleWithAFormat_IsRefused")]
    [TestCase("Built {Count,6} widgets", TestName = "Generate_AHoleWithAnAlignment_IsRefused")]
    [TestCase("Built } widgets", TestName = "Generate_AClosingBraceAlone_IsRefused")]
    [TestCase("Built {Count widgets", TestName = "Generate_AHoleThatNeverCloses_IsRefused")]
    public void Generate_ATemplateTheTypedCallRefuses_SaysSo(string template)
    {
        var run = GeneratedByLogMessages.Over(Declaring("long count", template));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0112"));
    }

    [Test]
    public void Generate_AnAttributedLocalFunction_SaysSo()
    {
        const string Local = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static class Log
            {
                internal static void Run(JsonLinesLogger logger)
                {
                    [LogMessage(LogLevel.Information, "Idle")]
                    static void Idle(JsonLinesLogger logger)
                    {
                    }

                    Idle(logger);
                }
            }
            """;

        var run = GeneratedByLogMessages.Over(Local);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("it is not a method of a type"));
    }

    [Test]
    public void Generate_AnExtensionMethod_SaysSo()
    {
        const string Extension = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage(LogLevel.Information, "Idle")]
                internal static partial void Idle(this JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(Extension);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("extension method"));
    }

    // Everything an editor hands a generator while a line is being typed: the attribute's arguments do not
    // bind yet, so reading them would throw and the build would blame the generator for the half-written line.
    [Test]
    public void Generate_AnAttributeWithNoArgumentsYet_SaysSoRatherThanThrowing()
    {
        const string HalfWritten = """
            using Economicon.Core;
            using Microsoft.Extensions.Logging;

            internal static partial class Log
            {
                [LogMessage]
                internal static partial void Idle(JsonLinesLogger logger);
            }
            """;

        var run = GeneratedByLogMessages.Over(HalfWritten);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0111"));
        Assert.That(run.Messages, Does.Contain("no level and message"));
    }

    private static string Declaring(string parameters, string template) =>
        $$"""
        using Economicon.Core;
        using Microsoft.Extensions.Logging;

        internal static partial class Log
        {
            [LogMessage(LogLevel.Information, "{{template}}")]
            internal static partial void Wrote(JsonLinesLogger logger, {{parameters}});
        }
        """;
}
