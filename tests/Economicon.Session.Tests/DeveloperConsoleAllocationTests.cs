// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The console is on the frame path while it is open: a line it runs every frame allocates nothing, so no
/// garbage collection lands in a frame because the console is up (work/m5-devtools-console/goal.md,
/// <i>Performance</i>). Apart from the others, because an exact count needs the fixture to itself.
/// </summary>
[NonParallelizable]
public class DeveloperConsoleAllocationTests
{
    private const string TheLaneTheModsCommandIsAsked = "2";

    private static readonly RunnableEntry Step = new(
        new ConsoleEntry("world:step", [], "Runs one tick."),
        (in ControlRequest _, Utf8JsonWriter answer) => answer.WriteNumberValue(1));

    [Test]
    public void Run_OneLineOverAndOver_AllocatesNothingOnceItIsWarm()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host);
        var line = $"{ConsoleModule.Crates} {TheLaneTheModsCommandIsAsked}";

        var bytes = Allocation.Measure(warmUpRuns: 50, measuredRuns: 200, _ => Ran(console, line));

        Assert.That(bytes, Is.Zero);
    }

    // Runs the line and drops the answer: Allocation.Measure hands each run its number and takes no result.
    private static void Ran(DeveloperConsole console, string line) => _ = console.Run(line);

    private static DeveloperConsole TheConsoleOver(WorldHost host) =>
        new(new ConsoleRegistry([Step], host.Build([new ConsoleModule()])));
}
