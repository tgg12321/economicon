// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Apart from the fixtures that run in parallel: this one measures allocation, and the runtime charges a table
// it shares between threads to whichever thread is calling when another thread's calls fill it (progress.md, T16).
[NonParallelizable]
public class JsonLinesLogTests
{
    [Test]
    public void Log_GeneratedMethodOnANamedCategory_WritesOneLineCarryingContextLevelCategoryAndMessage()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.trade");

        LogMessages.MarketCleared(logger);
        log.Flush();

        var text = TextOf(output);
        Assert.That(text, Does.EndWith("\n"));
        Assert.That(text.AsSpan().Count('\n'), Is.EqualTo(1));
        using var line = JsonDocument.Parse(text);
        var root = line.RootElement;
        Assert.That(root.GetProperty("world").GetInt64(), Is.EqualTo(7));
        Assert.That(root.GetProperty("tick").GetInt64(), Is.EqualTo(42));
        Assert.That(root.GetProperty("system").GetString(), Is.EqualTo("market"));
        Assert.That(root.GetProperty("level").GetString(), Is.EqualTo("info"));
        Assert.That(root.GetProperty("category").GetString(), Is.EqualTo("testmod.trade"));
        Assert.That(root.GetProperty("message").GetString(), Is.EqualTo("Market cleared"));
    }

    [Test]
    public void Log_BelowTheEnabledLevel_WritesNothing()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        LogMessages.OffersConsidered(logger);
        log.Flush();

        Assert.That(output.Length, Is.Zero);
    }

    [TestCase(LogLevel.Debug)]
    [TestCase(LogLevel.None)]
    public void Log_CalledWithoutAskingWhetherTheLevelIsEnabled_WritesNothing(LogLevel level)
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        logger.Log(level, default, "Considered every offer", exception: null, static (state, _) => state);
        log.Flush();

        Assert.That(output.Length, Is.Zero);
    }

    [Test]
    public void Log_CharactersJsonMustEscape_ReadBackUnchanged()
    {
        const string Awkward = "quote \" backslash \\ newline \n return \r tab \t bell \u0007 unit \u001f é ☃ 😀";
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information) { System = Awkward };
        var logger = log.CreateLogger(Awkward);

        LogMessages.Note(logger, Awkward);
        log.Flush();

        var text = TextOf(output);
        Assert.That(text.AsSpan().Count('\n'), Is.EqualTo(1));
        using var line = JsonDocument.Parse(text);
        Assert.That(line.RootElement.GetProperty("system").GetString(), Is.EqualTo(Awkward));
        Assert.That(line.RootElement.GetProperty("category").GetString(), Is.EqualTo(Awkward));
        Assert.That(line.RootElement.GetProperty("message").GetString(), Is.EqualTo("Note: " + Awkward));
    }

    [Test]
    public void Write_TemplateWithAnIntegerAndAString_WritesExactlyTheseBytes()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.trade");

        logger.Write(LogLevel.Information, "Built {Count} widgets for {Owner}", 12, "Ana é ☃");
        log.Flush();

        Assert.That(TextOf(output), Is.EqualTo(
            """{"world":7,"tick":42,"system":"market","level":"info","category":"testmod.trade","message":"Built 12 widgets for Ana é ☃"}""" + "\n"));
    }

    [Test]
    public void Write_SameMessageAsAGeneratedMethod_WritesTheSameBytes()
    {
        const string Owner = "Ana \"the smith\"";
        using var generated = new MemoryStream();
        using var typed = new MemoryStream();
        var generatedLog = new JsonLinesLog(generated, world: 7, LogLevel.Information);
        var typedLog = new JsonLinesLog(typed, world: 7, LogLevel.Information);
        var generatedLogger = generatedLog.CreateLogger("testmod.trade");
        var typedLogger = typedLog.CreateLogger("testmod.trade");

        LogMessages.WidgetsBuilt(generatedLogger, long.MinValue, Owner);
        typedLogger.Write(LogLevel.Information, "Built {Count} widgets for {Owner}", long.MinValue, Owner);
        generatedLog.Flush();
        typedLog.Flush();

        Assert.That(TextOf(typed), Does.Contain("Built -9223372036854775808 widgets for Ana \\\"the smith\\\""));
        Assert.That(typed.ToArray(), Is.EqualTo(generated.ToArray()));
    }

    [TestCase(LogLevel.Trace, "trace")]
    [TestCase(LogLevel.Debug, "debug")]
    [TestCase(LogLevel.Information, "info")]
    [TestCase(LogLevel.Warning, "warn")]
    [TestCase(LogLevel.Error, "error")]
    [TestCase(LogLevel.Critical, "critical")]
    public void Write_AtEachLevel_WritesTheLevelsName(LogLevel level, string name)
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Trace);
        var logger = log.CreateLogger("testmod.trade");

        logger.Write(level, "Market cleared");
        log.Flush();

        using var line = JsonDocument.Parse(TextOf(output));
        Assert.That(line.RootElement.GetProperty("level").GetString(), Is.EqualTo(name));
    }

    [TestCase(LogLevel.Debug)]
    [TestCase(LogLevel.None)]
    public void Write_BelowTheEnabledLevel_WritesNothing(LogLevel level)
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        logger.Write(level, "Considered {Count} offers", 3);
        log.Flush();

        Assert.That(output.Length, Is.Zero);
    }

    [Test]
    public void Write_FewerValuesThanHoles_ThrowsNamingTheTemplateAndWritesNothing()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        Assert.That(
            () => logger.Write(LogLevel.Information, "Built {Count} widgets for {Owner}", 12),
            Throws.TypeOf<ArgumentException>().With.Property("ParamName").EqualTo("values")
                .And.Message.Contains("'Built {Count} widgets for {Owner}' has 2 holes and was given 1 values"));
        log.Flush();
        Assert.That(output.Length, Is.Zero);
    }

    [Test]
    public void Write_MoreValuesThanHoles_ThrowsNamingTheTemplateAndWritesNothing()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        Assert.That(
            () => logger.Write(LogLevel.Information, "Built {Count} widgets", 12, "Ana"),
            Throws.TypeOf<ArgumentException>().With.Property("ParamName").EqualTo("values")
                .And.Message.Contains("'Built {Count} widgets' has 1 holes and was given 2 values"));
        log.Flush();
        Assert.That(output.Length, Is.Zero);
    }

    [TestCase("Built {{Count}} widgets")]
    [TestCase("Built {Count}} widgets")]
    [TestCase("Built {Count:N0} widgets")]
    [TestCase("Built {Count,5} widgets")]
    [TestCase("Built {Count widgets")]
    [TestCase("Built Count} widgets")]
    [TestCase("Built {Co{unt} widgets")]
    [TestCase("Built widgets {")]
    public void Write_TemplateWithMoreThanTextAndNamedHoles_ThrowsNamingTheTemplateAndWritesNothing(string template)
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        Assert.That(
            () => logger.Write(LogLevel.Information, template, 12),
            Throws.TypeOf<ArgumentException>().With.Property("ParamName").EqualTo("template")
                .And.Message.Contains($"'{template}'"));
        log.Flush();
        Assert.That(output.Length, Is.Zero);
    }

    [Test]
    public void Write_TickAndSystemSetBetweenLines_EachLineCarriesThoseOfItsMoment()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 1, System = "market" };
        var logger = log.CreateLogger("testmod.trade");

        logger.Write(LogLevel.Information, "Market cleared");
        log.Tick = 2;
        log.System = "transport";
        logger.Write(LogLevel.Information, "Market cleared");
        log.Flush();

        Assert.That(TextOf(output), Is.EqualTo(
            """
            {"world":7,"tick":1,"system":"market","level":"info","category":"testmod.trade","message":"Market cleared"}
            {"world":7,"tick":2,"system":"transport","level":"info","category":"testmod.trade","message":"Market cleared"}

            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Write_NoString_WritesWhatTheGeneratedMethodWrites()
    {
        using var generated = new MemoryStream();
        using var typed = new MemoryStream();
        var generatedLog = new JsonLinesLog(generated, world: 7, LogLevel.Information);
        var typedLog = new JsonLinesLog(typed, world: 7, LogLevel.Information);
        var generatedLogger = generatedLog.CreateLogger("testmod.trade");
        var typedLogger = typedLog.CreateLogger("testmod.trade");

        LogMessages.Note(generatedLogger, null!);
        typedLogger.Write(LogLevel.Warning, "Note: {Text}", (string?)null);
        generatedLog.Flush();
        typedLog.Flush();

        Assert.That(TextOf(typed), Does.Contain("\"message\":\"Note: (null)\""));
        Assert.That(typed.ToArray(), Is.EqualTo(generated.ToArray()));
    }

    [Test]
    public void Write_MessageLongerThanTheBuffer_WritesItWhole()
    {
        var longText = string.Concat(Enumerable.Repeat("é \"quoted\" ☃ 😀 plain text\n", 10_000));
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        logger.Write(LogLevel.Information, "Note: {Text}", longText);
        log.Flush();

        using var line = JsonDocument.Parse(TextOf(output));
        Assert.That(line.RootElement.GetProperty("message").GetString(), Is.EqualTo("Note: " + longText));
    }

    // A number goes into the buffer whole, so one that starts where fewer than its twenty bytes are free has to
    // wait for the buffer to go to the stream: 65,517 is the first such place in 64 KB, 65,536 a full buffer.
    [Test]
    public void Write_NumberInAMessageWhereTheBufferEnds_IsWrittenWhole([Range(65_517, 65_536)] int offset)
    {
        var padding = new string('p', offset - MessageStart.Length);
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.trade");

        logger.Write(LogLevel.Information, "{Padding}{Number}", padding, long.MinValue);
        log.Flush();

        var text = TextOf(output);
        using var line = JsonDocument.Parse(text);
        Assert.That(line.RootElement.GetProperty("tick").GetInt64(), Is.EqualTo(42));
        Assert.That(line.RootElement.GetProperty("message").GetString(), Is.EqualTo(padding + LongestNumber));
        Assert.That(text.IndexOf(LongestNumber, StringComparison.Ordinal), Is.EqualTo(offset));
    }

    [Test]
    public void Write_TickWhereTheBufferEnds_IsWrittenWhole([Range(65_517, 65_536)] int offset)
    {
        const string TickStart = "{\"world\":7,\"tick\":";
        const string LineEnd = "\"}\n";
        var padding = new string('p', offset - MessageStart.Length - LineEnd.Length - TickStart.Length);
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.trade");

        logger.Write(LogLevel.Information, "{Padding}", padding);
        log.Tick = long.MinValue;
        logger.Write(LogLevel.Information, "Market cleared");
        log.Flush();

        var text = TextOf(output);
        var lines = text.Split('\n');
        using var first = JsonDocument.Parse(lines[0]);
        using var second = JsonDocument.Parse(lines[1]);
        Assert.That(first.RootElement.GetProperty("tick").GetInt64(), Is.EqualTo(42));
        Assert.That(first.RootElement.GetProperty("message").GetString(), Is.EqualTo(padding));
        Assert.That(second.RootElement.GetProperty("tick").GetInt64(), Is.EqualTo(long.MinValue));
        Assert.That(second.RootElement.GetProperty("message").GetString(), Is.EqualTo("Market cleared"));
        Assert.That(text.IndexOf(LongestNumber, StringComparison.Ordinal), Is.EqualTo(offset));
    }

    [Test]
    public void Write_LoneSurrogate_WritesTheReplacementCharacterSoTheLineIsValidUtf8()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        logger.Write(LogLevel.Information, "Note: {Text}", "half \ud83d emoji");
        log.Flush();

        using var line = JsonDocument.Parse(TextOf(output));
        Assert.That(line.RootElement.GetProperty("message").GetString(), Is.EqualTo("Note: half � emoji"));
    }

    [Test]
    public void Log_WithAnException_WritesItAfterTheMessage()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.trade");

        LogMessages.TradeFailed(logger, new InvalidOperationException("No \"stock\""));
        log.Flush();

        Assert.That(TextOf(output), Is.EqualTo(
            """{"world":7,"tick":42,"system":"market","level":"error","category":"testmod.trade","message":"Trade failed","exception":"System.InvalidOperationException: No \"stock\""}""" + "\n"));
    }

    [Test]
    public void Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall()
    {
        using var output = new MemoryStream(new byte[2 * 1024 * 1024]);
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.trade");
        LogMarketCleared(logger, calls: 1_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        LogMarketCleared(logger, calls: 10_000);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        log.Flush();

        Assert.That(allocated, Is.Zero);
        Assert.That(output.Position, Is.EqualTo(11_000 * MarketClearedLineBytes));
    }

    [Test]
    public void Write_AnIntegerAndAStringAfterWarmUp_AllocatesNothingPerCall()
    {
        using var output = new MemoryStream(new byte[2 * 1024 * 1024]);
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.trade");
        WriteWidgetsBuilt(logger, calls: 1_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        WriteWidgetsBuilt(logger, calls: 10_000);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        log.Flush();

        Assert.That(allocated, Is.Zero);
        Assert.That(output.Position, Is.EqualTo(11_000 * WidgetsBuiltLineBytes));
    }

    [Test]
    public void Constructor_NoOutput_ThrowsNamingOutput()
    {
        Assert.That(
            () => new JsonLinesLog(null!, world: 1, LogLevel.Information),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("output"));
    }

    [Test]
    public void CreateLogger_NoCategory_ThrowsNamingCategory()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);

        Assert.That(
            () => log.CreateLogger(null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("category"));
    }

    [Test]
    public void Log_NoFormatter_ThrowsNamingFormatter()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        Assert.That(
            () => logger.Log(LogLevel.Information, default, "Market cleared", exception: null, formatter: null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("formatter"));
    }

    [Test]
    public void Write_NoTemplate_ThrowsNamingTemplate()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");

        Assert.That(
            () => logger.Write(LogLevel.Information, null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("template"));
    }

    /// <summary>What a line of world 7, tick 42, system <c>market</c> and category <c>testmod.trade</c> holds before its message.</summary>
    private const string MessageStart =
        "{\"world\":7,\"tick\":42,\"system\":\"market\",\"level\":\"info\",\"category\":\"testmod.trade\",\"message\":\"";

    /// <summary><see cref="long.MinValue"/> as a line carries it: no other number takes as many bytes.</summary>
    private const string LongestNumber = "-9223372036854775808";

    /// <summary>The bytes of the line <see cref="LogMarketCleared"/> writes, its line feed included.</summary>
    private const int MarketClearedLineBytes = 109;

    /// <summary>The bytes of the line <see cref="WriteWidgetsBuilt"/> writes, its line feed included.</summary>
    private const int WidgetsBuiltLineBytes = 119;

    private static void LogMarketCleared(JsonLinesLogger logger, int calls)
    {
        for (var i = 0; i < calls; i++)
        {
            LogMessages.MarketCleared(logger);
        }
    }

    private static void WriteWidgetsBuilt(JsonLinesLogger logger, int calls)
    {
        for (var i = 0; i < calls; i++)
        {
            logger.Write(LogLevel.Information, "Built {Count} widgets for {Owner}", 12, "Ana");
        }
    }

    private static string TextOf(MemoryStream output) =>
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(output.ToArray());
}
