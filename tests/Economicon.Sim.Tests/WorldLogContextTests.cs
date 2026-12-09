// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldLogContextTests
{
    private static readonly string[] TheTwoSystems = [LoggingModule.First, LoggingModule.Second];
    private static readonly string[] TwoTicksOfTwoLines = ["0", "0", "1", "1"];

    // The log's own line about a tick's dropped lines carries no system.
    private static readonly string[] TheFirstSystemOfTwoTicksWithTheLogsOwnLineBetween =
        [LoggingModule.First, "", LoggingModule.First];

    [Test]
    public void Advance_BeforeEachSystem_SetsTheLogsSystemToThatSystemsId()
    {
        using var host = new WorldHost();
        var world = host.Build([new LoggingModule()]);

        world.Advance();

        Assert.That(FieldOnEachLine(host, "system"), Is.EqualTo(TheTwoSystems));
    }

    [Test]
    public void Advance_Twice_SetsTheLogsTickToTheTickEachLineWasWrittenIn()
    {
        using var host = new WorldHost();
        var world = host.Build([new LoggingModule()]);

        world.Advance();
        world.Advance();

        Assert.That(FieldOnEachLine(host, "tick"), Is.EqualTo(TwoTicksOfTwoLines));
    }

    // A line written between two ticks belongs to no system: the world leaves no system behind on the log.
    [Test]
    public void Advance_WhenTheTickIsOver_LeavesTheLogWithNoSystem()
    {
        using var host = new WorldHost();
        var world = host.Build([new LoggingModule()]);

        world.Advance();

        Assert.That(host.Log.System, Is.Empty);
    }

    /// <summary>
    /// How many lines a tick of a world may write is its host's to say, through the log it hands the world.
    /// The world moves the log on to each tick, so the limit is counted for that tick: with one line a tick,
    /// each tick's second line is dropped, and the log says so once the tick is over.
    /// </summary>
    [Test]
    public void Advance_WithALogOfOneLineATick_WritesEachTicksFirstLineAndCountsTheSecondAsDropped()
    {
        using var host = new WorldHost(logLinesPerTick: 1);
        var world = host.Build([new LoggingModule()]);

        world.Advance();
        world.Advance();

        Assert.That(FieldOnEachLine(host, "system"), Is.EqualTo(TheFirstSystemOfTwoTicksWithTheLogsOwnLineBetween));
        Assert.That(FieldOnEachLine(host, "message")[1], Is.EqualTo("Lines dropped over the limit of 1 a tick: 1"));
        Assert.That(host.Log.LinesDropped, Is.EqualTo(2));
    }

    private static string[] FieldOnEachLine(WorldHost host, string field)
    {
        var lines = host.Lines();
        var values = new string[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            using var line = JsonDocument.Parse(lines[i]);
            values[i] = line.RootElement.GetProperty(field).ToString();
        }

        return values;
    }
}
