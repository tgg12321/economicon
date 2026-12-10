// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The log methods the build writes (design section 9): the line one writes is the line the typed call
/// writes, down to the byte, and a call costs nothing on a tick path.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class TypedLogMessageTests
{
    // Room for every measured line, taken once, so the stream never grows while allocation is counted.
    private const int RoomForEveryLine = 4 * 1024 * 1024;

    [Test]
    public void MarketCleared_AMessageWithoutValues_WritesTheBytesTheTypedCallWrites()
    {
        var written = BytesOf(logger => TypedLogMessages.MarketCleared(logger));
        var byHand = BytesOf(logger => logger.Write(LogLevel.Information, "Market cleared"));

        Assert.That(Encoding.UTF8.GetString(written), Does.Contain("""
            "level":"info","category":"testmod.workshop","message":"Market cleared"
            """));
        Assert.That(written, Is.EqualTo(byHand));
    }

    [Test]
    public void WidgetsBuilt_AMessageWithValues_WritesTheBytesTheTypedCallWrites()
    {
        const string Owner = "Ana \"the smith\" é ☃";
        var written = BytesOf(logger => TypedLogMessages.WidgetsBuilt(logger, long.MinValue, Owner));
        var byHand = BytesOf(logger =>
            logger.Write(LogLevel.Information, "Built {Count} widgets for {Owner}", long.MinValue, Owner));

        Assert.That(
            Encoding.UTF8.GetString(written),
            Does.Contain("Built -9223372036854775808 widgets for Ana \\\"the smith\\\" é ☃"));
        Assert.That(written, Is.EqualTo(byHand));
    }

    [Test]
    public void EveryValue_EveryTypeALogLineHolds_WritesTheBytesTheTypedCallWrites()
    {
        var written = BytesOf(WriteEveryValue);
        var byHand = BytesOf(logger => logger.Write(
            LogLevel.Information,
            "{Count} {Small} {Unsigned} {Short} {Byte} {Letter} {Owner} {Missing}",
            -1L,
            int.MinValue,
            uint.MaxValue,
            short.MinValue,
            byte.MaxValue,
            'q',
            "guild",
            null));

        Assert.That(
            Encoding.UTF8.GetString(written),
            Does.Contain("-1 -2147483648 4294967295 -32768 255 113 guild (null)"));
        Assert.That(written, Is.EqualTo(byHand));
    }

    // A line a generated method writes goes out through the typed call, so the entity of the scope around it
    // reaches it the same way: the generator has nothing of its own to do for the field (design section 9).
    [Test]
    public void WidgetsBuilt_InsideAnEntityScope_CarriesThatEntityAsTheTypedCallDoes()
    {
        var cart = EntityId.Parse("3#5");
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.workshop");

        using (log.ForEntity(cart))
        {
            TypedLogMessages.WidgetsBuilt(logger, 12, "Ana");
            logger.Write(LogLevel.Information, "Built {Count} widgets for {Owner}", 12, "Ana");
        }

        log.Flush();

        var lines = Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.That(lines[0], Does.Contain("\"entity\":\"3#5\""));
        Assert.That(lines[0], Is.EqualTo(lines[1]));
    }

    [Test]
    public void OffersConsidered_BelowTheEnabledLevel_WritesNothing()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);

        TypedLogMessages.OffersConsidered(log.CreateLogger("testmod.workshop"));
        log.Flush();

        Assert.That(output.Length, Is.Zero);
    }

    // A line written while a tick runs cannot cost a byte: a collection is a hitch (performance rule). The
    // values travel as a span of LogValue the compiler lays out on the stack, so nothing here reaches the heap.
    [Test]
    public void EveryValue_AfterWarmUp_AllocatesNothingPerCall()
    {
        using var output = new MemoryStream(new byte[RoomForEveryLine]);
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.workshop");

        var allocated = Allocation.Measure(
            warmUpRuns: 1_000, measuredRuns: 10_000, _ => WriteEveryValue(logger));
        log.Flush();

        Assert.That(allocated, Is.Zero);
        Assert.That(output.Position, Is.GreaterThan(0));
    }

    [Test]
    public void MarketCleared_AfterWarmUp_AllocatesNothingPerCall()
    {
        using var output = new MemoryStream(new byte[RoomForEveryLine]);
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };
        var logger = log.CreateLogger("testmod.workshop");

        var allocated = Allocation.Measure(
            warmUpRuns: 1_000, measuredRuns: 10_000, _ => TypedLogMessages.MarketCleared(logger));
        log.Flush();

        Assert.That(allocated, Is.Zero);
        Assert.That(output.Position, Is.GreaterThan(0));
    }

    private static void WriteEveryValue(JsonLinesLogger logger) => TypedLogMessages.EveryValue(
        logger,
        count: -1L,
        small: int.MinValue,
        unsigned: uint.MaxValue,
        tally: short.MinValue,
        flag: byte.MaxValue,
        letter: 'q',
        owner: "guild",
        missing: null);

    private static byte[] BytesOf(Action<JsonLinesLogger> write)
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information) { Tick = 42, System = "market" };

        write(log.CreateLogger("testmod.workshop"));
        log.Flush();

        return output.ToArray();
    }
}
