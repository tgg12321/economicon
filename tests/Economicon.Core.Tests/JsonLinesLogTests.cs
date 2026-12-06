// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Core.Tests;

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

    private static string TextOf(MemoryStream output) => Encoding.UTF8.GetString(output.ToArray());
}
