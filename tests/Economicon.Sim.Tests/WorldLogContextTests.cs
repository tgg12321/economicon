// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldLogContextTests
{
    private static readonly string[] TheTwoSystems = [LoggingModule.First, LoggingModule.Second];
    private static readonly string[] TwoTicksOfTwoLines = ["0", "0", "1", "1"];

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
